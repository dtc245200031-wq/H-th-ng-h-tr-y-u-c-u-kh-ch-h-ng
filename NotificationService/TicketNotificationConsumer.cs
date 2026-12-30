using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportShared.Messaging;

namespace NotificationService;

public sealed class TicketNotificationConsumer(
    IOptions<RabbitMqSettings> settings,
    IHubContext<TicketHub> hub,
    ILogger<TicketNotificationConsumer> logger) : BackgroundService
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
                logger.LogError(exception, "Notification Service lost its RabbitMQ connection.");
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
        await RabbitMqTopology.DeclareTicketEventsQueueAsync(channel, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            TicketChangedMessage? message;
            try
            {
                message = JsonSerializer.Deserialize<TicketChangedMessage>(
                    delivery.Body.Span,
                    JsonOptions);
            }
            catch (JsonException exception)
            {
                logger.LogError(exception, "Discarding malformed ticket notification.");
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: cancellationToken);
                return;
            }

            if (message is null || message.TicketId <= 0)
            {
                logger.LogError("Discarding ticket notification with an invalid ticket ID.");
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: false,
                    cancellationToken: cancellationToken);
                return;
            }

            try
            {
                var recipientGroups = new HashSet<string>(StringComparer.Ordinal);
                if (!string.IsNullOrWhiteSpace(message.RequesterId))
                    recipientGroups.Add($"user:{message.RequesterId.Trim()}");
                if (!string.IsNullOrWhiteSpace(message.AssigneeId))
                    recipientGroups.Add($"user:{message.AssigneeId.Trim()}");
                if (!string.IsNullOrWhiteSpace(message.AssigneeGroup))
                    recipientGroups.Add($"team:{message.AssigneeGroup.Trim()}");

                await Task.WhenAll(recipientGroups.Select(group =>
                    hub.Clients.Group(group).SendAsync("TicketUpdated", message, cancellationToken)));
                await channel.BasicAckAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    cancellationToken: cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Could not broadcast an update for ticket {TicketId}; requeueing.",
                    message.TicketId);
                await channel.BasicNackAsync(
                    delivery.DeliveryTag,
                    multiple: false,
                    requeue: true,
                    cancellationToken: cancellationToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: RabbitMqTopology.TicketEventsQueue,
            autoAck: false,
            consumer: consumer,
            cancellationToken: cancellationToken);
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }
}
