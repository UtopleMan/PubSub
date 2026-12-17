using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory;

internal sealed record InMemorySubscription(
    string Exchange,
    string RoutingKey,
    Type ConsumerType,
    Func<IServiceProvider, byte[], CancellationToken, Task> Deliver)
{
    public static InMemorySubscription For<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        return new InMemorySubscription(topic.Exchange, topic.RoutingKey, typeof(TConsumer), DeliverAsync<T, TConsumer>);
    }

    private static async Task DeliverAsync<T, TConsumer>(IServiceProvider services, byte[] body, CancellationToken cancellationToken)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var dispatcher = PubSubDispatcherRegistry.GetOrFallback<T>();
        var message = dispatcher.Deserialize(body);
        await using var scope = services.CreateAsyncScope();
        var consumer = scope.ServiceProvider.GetRequiredService<TConsumer>();
        await dispatcher.InvokeAsync(consumer, message, cancellationToken);
    }
}
