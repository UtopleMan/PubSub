using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace PubSub.RabbitMQ;

public sealed class PubSubRabbitMqBuilder : IPubSubBuilder
{
    private readonly IServiceCollection _services;
    private readonly List<PubSubPublisherRegistration> _publishers = new();
    private readonly List<PubSubConsumerRegistration> _consumers = new();

    internal PubSubRabbitMqBuilder(IServiceCollection services) => _services = services;

    public IReadOnlyList<PubSubPublisherRegistration> Publishers => _publishers;
    public IReadOnlyList<PubSubConsumerRegistration> Consumers => _consumers;

    public PubSubRabbitMqBuilder Publish<T>() where T : class
    {
        var topic = PubSubTopicResolver.Resolve<T>();
        var mode = PubSubTopicResolver.ResolvePublishMode<T>();
        _publishers.Add(new PubSubPublisherRegistration(typeof(T), topic, mode));
        switch (mode)
        {
            case PublishMode.ConfirmPerMessage:
                _services.TryAddSingleton<IPublish<T>>(sp => new RabbitMqPublisher<T>(
                    sp.GetRequiredService<PubSubConnectionProvider>(),
                    topic,
                    PubSubTopicResolver.ResolvePublishTimeout<T>(),
                    sp.GetRequiredService<ILogger<RabbitMqPublisher<T>>>()));
                break;
            case PublishMode.Batched:
                var batched = PubSubTopicResolver.ResolveBatchedSettings<T>();
                _services.TryAddSingleton<IBatchPublish<T>>(sp => new RabbitMqBatchPublisher<T>(
                    sp.GetRequiredService<PubSubConnectionProvider>(),
                    topic,
                    batched,
                    sp.GetRequiredService<ILogger<RabbitMqBatchPublisher<T>>>()));
                break;
            case PublishMode.FireAndForget:
                _services.TryAddSingleton<IFireAndForgetPublish<T>>(sp => new RabbitMqFireAndForgetPublisher<T>(
                    sp.GetRequiredService<PubSubConnectionProvider>(),
                    topic,
                    sp.GetRequiredService<ILogger<RabbitMqFireAndForgetPublisher<T>>>()));
                break;
        }
        return this;
    }

    public PubSubRabbitMqBuilder Subscribe<T, TConsumer>(
        string? queueName = null, int? concurrencyOverride = null, int? prefetchOverride = null)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        var topic = PubSubTopicResolver.Resolve<T>();
        if (queueName is not null)
        {
            topic = new PubSubTopicAttribute(topic.RoutingKey)
            {
                Exchange = topic.Exchange,
                Queue = queueName,
            };
        }
        // A null override defers to the [ConsumerPrefetch]/[ConsumerConcurrency] attribute so a consumer can
        // ship serial (default 1) yet scale via runtime config — an env change, not a recompile.
        var prefetch = prefetchOverride is { } p
            ? ClampToConsumerCount(p)
            : PubSubTopicResolver.ResolveConsumerPrefetch(typeof(TConsumer));
        var concurrency = concurrencyOverride is { } c
            ? ClampToConsumerCount(c)
            : PubSubTopicResolver.ResolveConsumerConcurrency(typeof(TConsumer));
        return AddConsumer<T, TConsumer>(new PubSubConsumerRegistration(typeof(T), typeof(TConsumer), topic, prefetch, concurrency));
    }

    /// <summary>
    /// Every process gets its own copy of each message, on an exclusive, auto-delete queue that goes
    /// with the process. Meant for notices that refresh in-memory state, such as a cache or a live view:
    /// a message published while no process listens is lost, and a failed one is dropped, not dead-lettered.
    /// </summary>
    public PubSubRabbitMqBuilder SubscribeBroadcast<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T> =>
        AddConsumer<T, TConsumer>(new PubSubConsumerRegistration(
            typeof(T),
            typeof(TConsumer),
            PubSubTopicResolver.Resolve<T>(),
            PubSubTopicResolver.ResolveConsumerPrefetch(typeof(TConsumer)),
            PubSubTopicResolver.ResolveConsumerConcurrency(typeof(TConsumer)),
            IsBroadcast: true));

    IPubSubBuilder IPubSubBuilder.Publish<T>() => Publish<T>();

    IPubSubBuilder IPubSubBuilder.Subscribe<T, TConsumer>(
        string? queueName, int? concurrencyOverride, int? prefetchOverride) =>
        Subscribe<T, TConsumer>(queueName, concurrencyOverride, prefetchOverride);

    IPubSubBuilder IPubSubBuilder.SubscribeBroadcast<T, TConsumer>() => SubscribeBroadcast<T, TConsumer>();

    private PubSubRabbitMqBuilder AddConsumer<T, TConsumer>(PubSubConsumerRegistration registration)
        where T : class
        where TConsumer : class, ISubscribeTo<T>
    {
        _consumers.Add(registration);
        _services.TryAddScoped<TConsumer>();
        _services.AddSingleton<IHostedService>(sp => new RabbitMqConsumerHost<T, TConsumer>(
            sp.GetRequiredService<PubSubConnectionProvider>(),
            sp.GetRequiredService<PubSubRabbitMqOptions>(),
            sp,
            registration,
            sp.GetRequiredService<ILogger<RabbitMqConsumerHost<T, TConsumer>>>()));
        return this;
    }

    private static ushort ClampToConsumerCount(int value) =>
        value < 1 ? (ushort)1 : value > ushort.MaxValue ? ushort.MaxValue : (ushort)value;
}

public sealed record PubSubPublisherRegistration(Type MessageType, PubSubTopicAttribute Topic, PublishMode Mode);

public sealed record PubSubConsumerRegistration(
    Type MessageType,
    Type ConsumerType,
    PubSubTopicAttribute Topic,
    ushort Prefetch,
    ushort Concurrency,
    bool IsBroadcast = false);
