using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace PubSub.InMemory;

/// <summary>
/// The in-memory transport for tests: routes, queues and delivers each publish to completion, and records what
/// was published. One instance per container; a test builds its own.
/// </summary>
public sealed class InMemoryTransport : IDisposable
{
    private readonly IServiceProvider services;
    private readonly IReadOnlyList<InMemorySubscription> subscriptions;
    private readonly Lock recordGate = new();
    private readonly List<object> published = [];
    private readonly List<InMemoryDeadLetter> deadLetters = [];
    private readonly ConcurrentQueue<InMemoryEnvelope> queue = new();
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();

    // Set only inside DrainAsync, so it flows into consumers but never back out to the outer publisher.
    private readonly AsyncLocal<bool> delivering = new();

    internal InMemoryTransport(IServiceProvider services, IReadOnlyList<InMemorySubscription> subscriptions)
    {
        this.services = services;
        this.subscriptions = subscriptions;
    }

    /// <summary>Every message of contract <typeparamref name="T"/> published so far, in publish order.</summary>
    public IReadOnlyList<T> Published<T>()
    {
        lock (recordGate)
        {
            return [.. published.OfType<T>()];
        }
    }

    /// <summary>Every failed <c>Subscribe</c> delivery so far. A failed broadcast delivery is dropped, not dead-lettered.</summary>
    public IReadOnlyList<InMemoryDeadLetter> DeadLetters
    {
        get
        {
            lock (recordGate)
            {
                return [.. deadLetters];
            }
        }
    }

    /// <summary>Cancels the token every consumer received, as a broker connection closing would.</summary>
    public void Dispose()
    {
        lifetime.Cancel();
        lifetime.Dispose();
    }

    internal async Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : class
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        var body = PubSubDispatcherRegistry.GetOrFallback<T>().Serialize(message);
        lock (recordGate)
        {
            published.Add(message);
        }
        var routingKey = message is IRoutingKeyProvider provider ? provider.GetRoutingKey() : topic.RoutingKey;
        var envelope = new InMemoryEnvelope(topic.Exchange, routingKey, body);
        if (delivering.Value)
        {
            queue.Enqueue(envelope);
            return;
        }

        await gate.WaitAsync(cancellationToken);
        try
        {
            queue.Enqueue(envelope);
            await DrainAsync();
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task DrainAsync()
    {
        delivering.Value = true;
        while (queue.TryDequeue(out var envelope))
        {
            await DeliverAsync(envelope);
        }
    }

    private async Task DeliverAsync(InMemoryEnvelope envelope)
    {
        var firstSubscriptionPerQueue = subscriptions
            .Where(s => s.Exchange == envelope.Exchange && s.RoutingKey == envelope.RoutingKey)
            .DistinctBy(s => s.Queue);
        foreach (var subscription in firstSubscriptionPerQueue)
        {
            await DeliverAsync(subscription, envelope.Body);
        }
    }

    private async Task DeliverAsync(InMemorySubscription subscription, byte[] body)
    {
        if (await subscription.Deliver(services, body, lifetime.Token) is not { } failure)
        {
            return;
        }

        if (subscription.IsBroadcast)
        {
            services.GetService<ILogger<InMemoryTransport>>()?.LogError(failure.Exception,
                "Broadcast consumer {Consumer} failed on queue {Queue}; the message is dropped, not dead-lettered.",
                subscription.ConsumerType.FullName, subscription.Queue);
            return;
        }

        lock (recordGate)
        {
            deadLetters.Add(new InMemoryDeadLetter(failure.Message, subscription.ConsumerType, subscription.Queue, failure.Exception));
        }
    }
}
