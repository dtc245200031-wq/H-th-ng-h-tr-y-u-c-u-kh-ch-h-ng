using RabbitMQ.Client;

namespace SupportShared.Messaging;

public static class RabbitMqTopology
{
    public const string AssignmentQueue = "ticket.assignment";
    public const string AssignmentDeadLetterQueue = "ticket.assignment.dead";
    public const string TicketEventsQueue = "ticket.events";
    public const string TicketEventsDeadLetterQueue = "ticket.events.dead";

    public static async Task DeclareAssignmentQueueAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(
            queue: AssignmentDeadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = AssignmentDeadLetterQueue
        };
        await channel.QueueDeclareAsync(
            queue: AssignmentQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments,
            cancellationToken: cancellationToken);
    }

    public static Task DeclareTicketEventsQueueAsync(
        IChannel channel,
        CancellationToken cancellationToken)
    {
        return DeclareQueueWithDeadLetterAsync(
            channel,
            TicketEventsQueue,
            TicketEventsDeadLetterQueue,
            cancellationToken);
    }

    private static async Task DeclareQueueWithDeadLetterAsync(
        IChannel channel,
        string queue,
        string deadLetterQueue,
        CancellationToken cancellationToken)
    {
        await channel.QueueDeclareAsync(
            queue: deadLetterQueue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var arguments = new Dictionary<string, object?>
        {
            ["x-dead-letter-exchange"] = "",
            ["x-dead-letter-routing-key"] = deadLetterQueue
        };
        await channel.QueueDeclareAsync(
            queue: queue,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: arguments,
            cancellationToken: cancellationToken);
    }
}
