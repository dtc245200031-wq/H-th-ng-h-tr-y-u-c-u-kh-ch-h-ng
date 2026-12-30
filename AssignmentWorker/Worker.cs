using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportShared.Messaging;
using SupportShared.Models;
using SupportShared.Persistence;

namespace AssignmentWorker;

public sealed class Worker(
    IOptions<RabbitMqSettings> settings,
    IServiceScopeFactory scopeFactory,
    IMessagePublisher publisher,
    ILogger<Worker> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Assignment Worker lost its RabbitMQ connection.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        var options = settings.Value;
        var factory = new ConnectionFactory
        {
            HostName = options.HostName,
            Port = options.Port,
            UserName = options.UserName,
            Password = options.Password
        };

        await using var connection = await factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(
            cancellationToken: cancellationToken);
        await RabbitMqTopology.DeclareAssignmentQueueAsync(channel, cancellationToken);
        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            TicketAssignmentMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<TicketAssignmentMessage>(
                    delivery.Body.Span,
                    JsonOptions);
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "Discarding malformed assignment message.");
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken);
                return;
            }

            if (message is null || message.TicketId <= 0)
            {
                logger.LogError("Discarding assignment message with an invalid ticket ID.");
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken);
                return;
            }

            try
            {
                await AssignAsync(message.TicketId, cancellationToken);
                await channel.BasicAckAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    cancellationToken);
            }
            catch (KeyNotFoundException exception)
            {
                logger.LogError(exception, "Ticket {TicketId} does not exist; dead-lettering.", message.TicketId);
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to assign ticket {TicketId}; requeueing.", message.TicketId);
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: RabbitMqTopology.AssignmentQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }

    private async Task AssignAsync(int ticketId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<SupportDbContext>();
        var ticket = await database.Tickets
            .Include(item => item.History)
            .SingleOrDefaultAsync(item => item.Id == ticketId, cancellationToken);
        if (ticket is null)
            throw new KeyNotFoundException($"Ticket {ticketId} was not found.");

        var assignmentChanged = ticket.Status == TicketStatus.New && ticket.AssigneeGroup is null;
        if (assignmentChanged)
        {
            ticket.AssigneeGroup = ticket.Priority is TicketPriority.High or TicketPriority.Urgent
                ? "Priority Support"
                : "General Support";
            ticket.Status = TicketStatus.Assigned;
            ticket.UpdatedAt = DateTimeOffset.UtcNow;
            ticket.History.Add(new TicketHistoryEntry
            {
                At = ticket.UpdatedAt,
                Status = ticket.Status,
                AssigneeGroup = ticket.AssigneeGroup,
                Action = $"Automatically assigned to {ticket.AssigneeGroup}"
            });
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Ticket {TicketId} with priority {Priority} assigned to {Group}.",
                ticket.Id,
                ticket.Priority,
                ticket.AssigneeGroup);

            await publisher.PublishAsync(
                RabbitMqTopology.TicketEventsQueue,
                new TicketChangedMessage(
                    ticket.Id,
                    ticket.RequesterId,
                    ticket.Status.ToString(),
                    ticket.AssigneeId,
                    ticket.AssigneeGroup,
                    "StatusAndAssigneeChanged"),
                cancellationToken);
        }
    }
}
