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
    private readonly SemaphoreSlim publishGate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();

    // Captured once so a drain still running when the transport is disposed can hand consumers the cancelled token.
    private readonly CancellationToken lifetimeToken;
    private int activeOuterPublishes;
    private bool isDisposed;

    // Set only inside DrainAsync, so it flows into consumers but never back out to the outer publisher.
    private readonly AsyncLocal<bool> isDelivering = new();

    internal InMemoryTransport(IServiceProvider services, IReadOnlyList<InMemorySubscription> subscriptions)
    {
        this.services = services;
        this.subscriptions = subscriptions;
        lifetimeToken = lifetime.Token;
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

    /// <summary>
    /// Cancels the token every consumer received, as a broker connection closing would. A cascade already running
    /// completes with that token; a later outer publish throws <see cref="ObjectDisposedException"/>.
    /// </summary>
    public void Dispose()
    {
        bool isIdle;
        lock (recordGate)
        {
            if (isDisposed)
            {
                return;
            }
            isDisposed = true;
            isIdle = activeOuterPublishes == 0;
        }
        lifetime.Cancel();
        if (isIdle)
        {
            DisposeResources();
        }
    }

    internal async Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : class
    {
        if (isDelivering.Value)
        {
            queue.Enqueue(Record(message));
            return;
        }

        BeginOuterPublish();
        try
        {
            InMemoryEnvelope envelope = Record(message);
            await publishGate.WaitAsync(cancellationToken);
            try
            {
                queue.Enqueue(envelope);
                await DrainAsync();
            }
            finally
            {
                publishGate.Release();
            }
        }
        finally
        {
            EndOuterPublish();
        }
    }

    private InMemoryEnvelope Record<T>(T message) where T : class
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        byte[] body = PubSubDispatcherRegistry.GetOrFallback<T>().Serialize(message);
        lock (recordGate)
        {
            published.Add(message);
        }
        string routingKey = message is IRoutingKeyProvider provider ? provider.GetRoutingKey() : topic.RoutingKey;
        return new InMemoryEnvelope(topic.Exchange, routingKey, body);
    }

    private void BeginOuterPublish()
    {
        lock (recordGate)
        {
            ObjectDisposedException.ThrowIf(isDisposed, this);
            activeOuterPublishes++;
        }
    }

    // The last outer publish to finish after Dispose frees the gate and the lifetime, so neither is disposed under it.
    private void EndOuterPublish()
    {
        bool isLastAfterDispose;
        lock (recordGate)
        {
            activeOuterPublishes--;
            isLastAfterDispose = isDisposed && activeOuterPublishes == 0;
        }
        if (isLastAfterDispose)
        {
            DisposeResources();
        }
    }

    private void DisposeResources()
    {
        publishGate.Dispose();
        lifetime.Dispose();
    }

    // Takes no publisher token on purpose: a cascade runs to completion, as cancelling between messages would strand
    // the rest of the queue, and consumers get the transport's lifetime token instead.
    private async Task DrainAsync()
    {
        isDelivering.Value = true;
        while (queue.TryDequeue(out InMemoryEnvelope? envelope))
        {
            await DeliverAsync(envelope);
        }
    }

    private async Task DeliverAsync(InMemoryEnvelope envelope)
    {
        IEnumerable<InMemorySubscription> firstSubscriptionPerQueue = subscriptions
            .Where(s => s.Exchange == envelope.Exchange && s.RoutingKey == envelope.RoutingKey)
            .DistinctBy(s => s.Queue);
        foreach (InMemorySubscription subscription in firstSubscriptionPerQueue)
        {
            await DeliverAsync(subscription, envelope.Body);
        }
    }

    private async Task DeliverAsync(InMemorySubscription subscription, byte[] body)
    {
        if (await subscription.Deliver(services, body, lifetimeToken) is not { } failure)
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
