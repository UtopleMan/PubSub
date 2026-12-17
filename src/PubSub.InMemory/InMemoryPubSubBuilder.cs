using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PubSub.InMemory;

internal sealed class InMemoryPubSubBuilder(IServiceCollection services) : IPubSubBuilder
{
    public IPubSubBuilder Publish<T>() where T : class
    {
        PubSubTopicResolver.Resolve(typeof(T));
        switch (PubSubTopicResolver.ResolvePublishMode<T>())
        {
            case PublishMode.ConfirmPerMessage:
                services.TryAddSingleton<IPublish<T>, InMemoryPublisher<T>>();
                break;
            case PublishMode.Batched:
                services.TryAddSingleton<IBatchPublish<T>, InMemoryPublisher<T>>();
                break;
            case PublishMode.FireAndForget:
                services.TryAddSingleton<IFireAndForgetPublish<T>, InMemoryPublisher<T>>();
                break;
        }
        return this;
    }

    /// <summary>
    /// <paramref name="concurrencyOverride"/> and <paramref name="prefetchOverride"/> are accepted for parity with
    /// RabbitMQ and ignored: the in-memory transport delivers one message at a time to completion, so there is no
    /// concurrency or prefetch to tune.
    /// </summary>
    public IPubSubBuilder Subscribe<T, TConsumer>(
        string? queueName = null, int? concurrencyOverride = null, int? prefetchOverride = null)
        where T : class
        where TConsumer : class, ISubscribeTo<T> =>
        AddSubscription<T, TConsumer>(InMemorySubscription.For<T, TConsumer>(queueName));

    public IPubSubBuilder SubscribeBroadcast<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T> =>
        AddSubscription<T, TConsumer>(InMemorySubscription.BroadcastFor<T, TConsumer>());

    private InMemoryPubSubBuilder AddSubscription<T, TConsumer>(InMemorySubscription subscription)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        // Registered in the container rather than held here, so a second AddPubSubInMemory call adds to the first.
        services.AddSingleton(subscription);
        services.TryAddScoped<TConsumer>();
        return this;
    }
}
