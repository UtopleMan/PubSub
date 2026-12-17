using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory;

internal sealed record InMemorySubscription(
    string Exchange,
    string RoutingKey,
    string Queue,
    Type ConsumerType,
    bool IsBroadcast,
    Func<IServiceProvider, byte[], CancellationToken, Task<(object Message, Exception Exception)?>> Deliver)
{
    public static InMemorySubscription For<T, TConsumer>(string? queueName)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        var queue = queueName ?? PubSubTopicResolver.ResolveQueueName(topic, typeof(TConsumer));
        return new InMemorySubscription(topic.Exchange, topic.RoutingKey, queue, typeof(TConsumer), false, DeliverAsync<T, TConsumer>);
    }

    public static InMemorySubscription BroadcastFor<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));

        // Mirrors the broker-named, exclusive queue RabbitMQ declares per broadcast subscription.
        var queue = $"amq.gen-{Guid.NewGuid():N}";
        return new InMemorySubscription(topic.Exchange, topic.RoutingKey, queue, typeof(TConsumer), true, DeliverAsync<T, TConsumer>);
    }

    private static async Task<(object Message, Exception Exception)?> DeliverAsync<T, TConsumer>(
        IServiceProvider services, byte[] body, CancellationToken cancellationToken)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var dispatcher = PubSubDispatcherRegistry.GetOrFallback<T>();
        T message;
        try
        {
            message = dispatcher.Deserialize(body);
        }
        catch (Exception exception)
        {
            return (body, exception);
        }

        try
        {
            await using var scope = services.CreateAsyncScope();
            var consumer = scope.ServiceProvider.GetRequiredService<TConsumer>();
            await dispatcher.InvokeAsync(consumer, message, cancellationToken);
            return null;
        }
        catch (Exception exception)
        {
            return (message, exception);
        }
    }
}
