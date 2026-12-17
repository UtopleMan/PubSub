namespace PubSub.InMemory;

internal sealed class InMemoryPublisher<T>(InMemoryTransport transport) : IPublish<T>, IBatchPublish<T>, IFireAndForgetPublish<T>
    where T : class
{
    public Task PublishAsync(T message, CancellationToken cancellationToken = default) =>
        transport.PublishAsync(message, cancellationToken);
}
