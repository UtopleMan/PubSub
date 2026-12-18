using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory;

/// <summary>A delivery that failed: the consumer's copy of the message, or the raw body when it could not be deserialized.</summary>
internal sealed record DeliveryFailure(object Message, Exception Exception);

internal sealed record InMemorySubscription(
    string Exchange,
    string RoutingKey,
    string Queue,
    Type ConsumerType,
    bool IsBroadcast,
    Func<IServiceProvider, byte[], CancellationToken, Task<DeliveryFailure?>> Deliver)
{
    private readonly TopicBinding binding = new(RoutingKey);

    public bool Matches(InMemoryEnvelope envelope) => Exchange == envelope.Exchange && binding.Matches(envelope.RoutingKey);

    public static InMemorySubscription For<T, TConsumer>(string? queueName)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        string queue = queueName ?? PubSubTopicResolver.ResolveQueueName(topic, typeof(TConsumer));
        return new InMemorySubscription(topic.Exchange, topic.RoutingKey, queue, typeof(TConsumer), false, DeliverAsync<T, TConsumer>);
    }

    public static InMemorySubscription BroadcastFor<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));

        // Mirrors the broker-named, exclusive queue RabbitMQ declares per broadcast subscription.
        string queue = $"amq.gen-{Guid.NewGuid():N}";
        return new InMemorySubscription(topic.Exchange, topic.RoutingKey, queue, typeof(TConsumer), true, DeliverAsync<T, TConsumer>);
    }

    private static async Task<DeliveryFailure?> DeliverAsync<T, TConsumer>(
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
        // Any deserializer failure must become a dead letter, as on RabbitMQ; the serializer is pluggable, so its
        // exception types are unknown here.
        catch (Exception exception)
        {
            return new DeliveryFailure(body, exception);
        }

        try
        {
            await using var scope = services.CreateAsyncScope();
            var consumer = scope.ServiceProvider.GetRequiredService<TConsumer>();
            await dispatcher.InvokeAsync(consumer, message, cancellationToken);
            return null;
        }
        // Consumer code is arbitrary: whatever it throws is dead-lettered (or dropped for broadcast) and must never
        // reach the publisher.
        catch (Exception exception)
        {
            return new DeliveryFailure(message, exception);
        }
    }
}
