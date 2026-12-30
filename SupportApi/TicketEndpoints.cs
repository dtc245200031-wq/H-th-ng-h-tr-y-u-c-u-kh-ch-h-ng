using Microsoft.AspNetCore.Http.HttpResults;
using SupportApi.Contracts;
using SupportApi.Services;
using SupportShared.Messaging;
using SupportShared.Models;

namespace SupportApi;

public static class TicketEndpoints
{
    public static WebApplication MapTicketEndpoints(this WebApplication app)
    {
        app.MapPost("/tickets", async Task<Results<Created<TicketResponse>, ValidationProblem>> (
            CreateTicketRequest request,
            ITicketService tickets,
            IMessagePublisher publisher,
            CancellationToken cancellationToken) =>
        {
            if (!Enum.IsDefined(request.Priority))
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    [nameof(request.Priority)] = ["Priority is invalid."]
                });

            var ticket = await tickets.CreateAsync(request, cancellationToken);
            await publisher.PublishAsync(
                RabbitMqTopology.AssignmentQueue,
                new TicketAssignmentMessage(ticket.Id),
                cancellationToken);
            return TypedResults.Created($"/tickets/{ticket.Id}", ticket);
        })
            .WithName("CreateTicket")
            .WithSummary("Create a support ticket")
            .WithDescription("Persists a ticket and queues it for priority-based worker assignment.")
            .Produces<TicketResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapGet("/tickets", async Task<Ok<IReadOnlyList<TicketResponse>>> (
            ITicketService tickets,
            CancellationToken cancellationToken) =>
                TypedResults.Ok(await tickets.GetAllAsync(cancellationToken)))
            .WithName("GetTickets")
            .WithSummary("List support tickets")
            .WithDescription("Returns support tickets ordered by creation time.")
            .Produces<IReadOnlyList<TicketResponse>>();

        app.MapGet("/tickets/{id:int}", async Task<Results<Ok<TicketResponse>, NotFound>> (
            int id,
            ITicketService tickets,
            CancellationToken cancellationToken) =>
        {
            var ticket = await tickets.GetByIdAsync(id, cancellationToken);
            return ticket is null ? TypedResults.NotFound() : TypedResults.Ok(ticket);
        })
            .WithName("GetTicketById")
            .WithSummary("Get a support ticket")
            .WithDescription("Returns one ticket, including its status history.")
            .Produces<TicketResponse>()
            .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/users/{userId}/tickets",
            async Task<Ok<IReadOnlyList<TicketResponse>>> (
                string userId,
                ITicketService tickets,
                CancellationToken cancellationToken) =>
                    TypedResults.Ok(await tickets.GetByRequesterAsync(userId, cancellationToken)))
            .WithName("GetUserTickets")
            .WithSummary("List tickets submitted by a user")
            .WithDescription("Returns tickets whose requester ID matches the supplied user ID.")
            .Produces<IReadOnlyList<TicketResponse>>();

        app.MapPost("/tickets/{id:int}/queue",
            async Task<Results<Accepted<TicketResponse>, NotFound>> (
                int id,
                ITicketService tickets,
                IMessagePublisher publisher,
                CancellationToken cancellationToken) =>
            {
                var ticket = await tickets.QueueAsync(id, cancellationToken);
                if (ticket is null)
                    return TypedResults.NotFound();

                await publisher.PublishAsync(
                    RabbitMqTopology.AssignmentQueue,
                    new TicketAssignmentMessage(id),
                    cancellationToken);
                await PublishChangeAsync(publisher, id, ticket, cancellationToken);
                return TypedResults.Accepted($"/tickets/{id}", ticket.Ticket);
            })
            .WithName("QueueTicket")
            .WithSummary("Queue a ticket for assignment")
            .WithDescription("Resets the assignment and sends the ticket to the Assignment Worker.")
            .Produces<TicketResponse>(StatusCodes.Status202Accepted)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost("/tickets/{id:int}/assign",
            async Task<Results<Ok<TicketResponse>, NotFound>> (
                int id,
                AssignTicketRequest request,
                ITicketService tickets,
                IMessagePublisher publisher,
                CancellationToken cancellationToken) =>
            {
                var ticket = await tickets.AssignAsync(id, request, cancellationToken);
                if (ticket is null)
                    return TypedResults.NotFound();

                await PublishChangeAsync(publisher, id, ticket, cancellationToken);
                return TypedResults.Ok(ticket.Ticket);
            })
            .WithName("AssignTicket")
            .WithSummary("Manually assign a ticket")
            .WithDescription("Assigns a support employee and optionally records an assignment group.")
            .Produces<TicketResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPatch("/tickets/{id:int}/status",
            async Task<Results<Ok<TicketResponse>, NotFound, ValidationProblem>> (
                int id,
                UpdateTicketStatusRequest request,
                ITicketService tickets,
                IMessagePublisher publisher,
                CancellationToken cancellationToken) =>
            {
                if (!Enum.IsDefined(request.Status))
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [nameof(request.Status)] = ["Status is invalid."]
                    });

                var existing = await tickets.GetByIdAsync(id, cancellationToken);
                if (existing is null)
                    return TypedResults.NotFound();
                if (!TicketStatusRules.IsValidTransition(existing.Status, request.Status))
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        [nameof(request.Status)] =
                            [TicketStatusRules.GetValidationMessage(existing.Status, request.Status)]
                    });

                var ticket = await tickets.UpdateStatusAsync(id, request, cancellationToken);
                if (ticket is null)
                    return TypedResults.NotFound();

                await PublishChangeAsync(publisher, id, ticket, cancellationToken);
                return TypedResults.Ok(ticket.Ticket);
            })
            .WithName("UpdateTicketStatus")
            .WithSummary("Update a ticket status")
            .WithDescription("Changes a ticket status and publishes a realtime notification event.")
            .Produces<TicketResponse>()
            .Produces(StatusCodes.Status404NotFound)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static Task PublishChangeAsync(
        IMessagePublisher publisher,
        int ticketId,
        TicketMutationResult result,
        CancellationToken cancellationToken)
    {
        if (!result.StatusChanged && !result.AssigneeChanged)
            return Task.CompletedTask;

        var changeType = (result.StatusChanged, result.AssigneeChanged) switch
        {
            (true, true) => "StatusAndAssigneeChanged",
            (true, false) => "StatusChanged",
            _ => "AssigneeChanged"
        };
        var ticket = result.Ticket;
        return publisher.PublishAsync(
            RabbitMqTopology.TicketEventsQueue,
            new TicketChangedMessage(
                ticketId,
                ticket.RequesterId,
                ticket.Status.ToString(),
                ticket.AssigneeId,
                ticket.AssigneeGroup,
                changeType),
            cancellationToken);
    }
}
