using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace SupportShared.Messaging;

public sealed class RabbitMqMessagePublisher(
    IOptions<RabbitMqSettings> settings,
    ILogger<RabbitMqMessagePublisher> logger) : IMessagePublisher
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task PublishAsync<TMessage>(
        string queue,
        TMessage message,
        CancellationToken cancellationToken)
    {
        var options = settings.Value;
        var factory = new ConnectionFactory
        {
            HostName = options.HostName,
            Port = options.Port,
            UserName = options.UserName,
            Password = options.Password
        };

        BrokerUnreachableException? lastException = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(cancellationToken);
                await using var channel = await connection.CreateChannelAsync(
                    cancellationToken: cancellationToken);

                if (queue == RabbitMqTopology.AssignmentQueue)
                    await RabbitMqTopology.DeclareAssignmentQueueAsync(channel, cancellationToken);
                else if (queue == RabbitMqTopology.TicketEventsQueue)
                    await RabbitMqTopology.DeclareTicketEventsQueueAsync(channel, cancellationToken);
                else
                    throw new ArgumentOutOfRangeException(nameof(queue), queue, "Unknown RabbitMQ queue.");

                var properties = new BasicProperties { Persistent = true, ContentType = "application/json" };
                var body = JsonSerializer.SerializeToUtf8Bytes(message, JsonOptions);
                await channel.BasicPublishAsync(
                    exchange: "",
                    routingKey: queue,
                    mandatory: true,
                    basicProperties: properties,
                    body: body,
                    cancellationToken: cancellationToken);
                return;
            }
            catch (BrokerUnreachableException exception)
            {
                lastException = exception;
                logger.LogWarning(
                    exception,
                    "RabbitMQ unavailable while publishing to {Queue}. Attempt {Attempt}/3.",
                    queue,
                    attempt);
                if (attempt < 3)
                    await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
            }
        }

        if (lastException is not null)
        {
            logger.LogError(lastException, "RabbitMQ is unavailable while publishing to {Queue}.", queue);
            throw new MessageBrokerUnavailableException(
                "The message broker is unavailable. Start RabbitMQ and retry the operation.",
                lastException);
        }
    }
}
