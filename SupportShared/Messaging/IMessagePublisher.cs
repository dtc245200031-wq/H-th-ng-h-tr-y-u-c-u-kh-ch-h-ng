namespace SupportShared.Messaging;

public interface IMessagePublisher
{
    Task PublishAsync<TMessage>(
        string queue,
        TMessage message,
        CancellationToken cancellationToken);
}
