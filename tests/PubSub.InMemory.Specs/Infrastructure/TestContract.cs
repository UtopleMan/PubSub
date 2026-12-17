using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

/// <summary>A test contract a scenario names, with typed registration and publishing so the glue needs no reflection.</summary>
public interface ITestContract
{
    Type Type { get; }

    Type ConsumerType { get; }

    object Sample(string text);

    void Publish(IPubSubBuilder builder);

    void Subscribe(IPubSubBuilder builder);

    IReadOnlyList<object> Published(InMemoryTransport transport);

    void ResolvePublisher(IServiceProvider services, string publisherInterface);

    Task PublishAsync(IServiceProvider services, string publisherInterface, object message, CancellationToken cancellationToken);
}

public sealed class TestContract<T>(Func<string, T> sample) : ITestContract
    where T : class
{
    public Type Type => typeof(T);

    public Type ConsumerType => typeof(ConsumerOf<T>);

    public object Sample(string text) => sample(text);

    public void Publish(IPubSubBuilder builder) => builder.Publish<T>();

    public void Subscribe(IPubSubBuilder builder) => builder.Subscribe<T, ConsumerOf<T>>();

    public IReadOnlyList<object> Published(InMemoryTransport transport) => [.. transport.Published<T>()];

    public Task PublishAsync(IServiceProvider services, string publisherInterface, object message, CancellationToken cancellationToken) =>
        ResolvePublisher(services, publisherInterface)((T)message, cancellationToken);

    /// <summary>Resolves <typeparamref name="T"/>'s publisher by interface name; throws when it is not registered.</summary>
    public Func<T, CancellationToken, Task> ResolvePublisher(IServiceProvider services, string publisherInterface) =>
        publisherInterface switch
        {
            "IPublish" => services.GetRequiredService<IPublish<T>>().PublishAsync,
            "IBatchPublish" => services.GetRequiredService<IBatchPublish<T>>().PublishAsync,
            "IFireAndForgetPublish" => services.GetRequiredService<IFireAndForgetPublish<T>>().PublishAsync,
            _ => throw new ArgumentException($"No publisher interface named {publisherInterface}.", nameof(publisherInterface)),
        };

    void ITestContract.ResolvePublisher(IServiceProvider services, string publisherInterface) =>
        ResolvePublisher(services, publisherInterface);
}
