using System.Diagnostics.CodeAnalysis;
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
    // Guards the records, the queue, each drain's running flag and the dispose state, which change together.
    private readonly Lock stateGate = new();
    private readonly List<object> published = [];
    private readonly List<InMemoryDeadLetter> deadLetters = [];
    private readonly Queue<InMemoryEnvelope> queue = new();
    private readonly SemaphoreSlim publishGate = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();

    // Captured once so a drain still running when the transport is disposed can hand consumers the cancelled token.
    private readonly CancellationToken lifetimeToken;
    // Outer publishes in flight, plus Dispose while it cancels: whoever brings it to zero after Dispose frees the
    // gate and the lifetime, so neither is disposed under a user.
    private int resourceUsers;
    private bool isDisposed;

    // Set only inside DrainAsync, so it flows into consumers but never back out to the outer publisher. It also flows
    // into background work a consumer starts, which is why a publish checks that the drain is still running.
    private readonly AsyncLocal<Drain?> currentDrain = new();

    internal InMemoryTransport(IServiceProvider services, IReadOnlyList<InMemorySubscription> subscriptions)
    {
        this.services = services;
        this.subscriptions = subscriptions;
        lifetimeToken = lifetime.Token;
    }

    /// <summary>Every message of contract <typeparamref name="T"/> published so far, in publish order.</summary>
    public IReadOnlyList<T> Published<T>()
    {
        lock (stateGate)
        {
            return [.. published.OfType<T>()];
        }
    }

    /// <summary>Every failed <c>Subscribe</c> delivery so far. A failed broadcast delivery is dropped, not dead-lettered.</summary>
    public IReadOnlyList<InMemoryDeadLetter> DeadLetters
    {
        get
        {
            lock (stateGate)
            {
                return [.. deadLetters];
            }
        }
    }

    /// <summary>
    /// Cancels the token every consumer received, as a broker connection closing would. A cascade already running
    /// completes with that token; a later outer publish, or one still waiting for that cascade, throws
    /// <see cref="ObjectDisposedException"/>.
    /// </summary>
    public void Dispose()
    {
        lock (stateGate)
        {
            if (isDisposed)
            {
                return;
            }
            isDisposed = true;
            resourceUsers++;
        }
        try
        {
            lifetime.Cancel();
        }
        finally
        {
            ReleaseResources();
        }
    }

    internal async Task PublishAsync<T>(T message, CancellationToken cancellationToken) where T : class
    {
        InMemoryEnvelope envelope = EnvelopeFor(message);
        if (TryEnqueueIntoRunningDrain(message, envelope))
        {
            return;
        }

        BeginOuterPublish(message);
        try
        {
            await publishGate.WaitAsync(cancellationToken);
            try
            {
                EnqueueUnlessDisposed(envelope);
                await DrainAsync();
            }
            finally
            {
                publishGate.Release();
            }
        }
        finally
        {
            ReleaseResources();
        }
    }

    private static InMemoryEnvelope EnvelopeFor<T>(T message) where T : class
    {
        var topic = PubSubTopicResolver.Resolve(typeof(T));
        byte[] body = PubSubDispatcherRegistry.GetOrFallback<T>().Serialize(message);
        string routingKey = message is IRoutingKeyProvider provider ? provider.GetRoutingKey() : topic.RoutingKey;
        return new InMemoryEnvelope(topic.Exchange, routingKey, body);
    }

    private bool TryEnqueueIntoRunningDrain(object message, InMemoryEnvelope envelope)
    {
        if (currentDrain.Value is not { } drain)
        {
            return false;
        }
        lock (stateGate)
        {
            if (!drain.IsRunning)
            {
                return false;
            }
            published.Add(message);
            queue.Enqueue(envelope);
            return true;
        }
    }

    private void BeginOuterPublish(object message)
    {
        lock (stateGate)
        {
            ObjectDisposedException.ThrowIf(isDisposed, this);
            resourceUsers++;
            published.Add(message);
        }
    }

    // An outer publish that waited at the gate while Dispose ran must not start a drain.
    private void EnqueueUnlessDisposed(InMemoryEnvelope envelope)
    {
        lock (stateGate)
        {
            ObjectDisposedException.ThrowIf(isDisposed, this);
            queue.Enqueue(envelope);
        }
    }

    private void ReleaseResources()
    {
        bool isLastAfterDispose;
        lock (stateGate)
        {
            resourceUsers--;
            isLastAfterDispose = isDisposed && resourceUsers == 0;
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
        var drain = new Drain();
        currentDrain.Value = drain;
        while (TryDequeue(drain, out InMemoryEnvelope? envelope))
        {
            await DeliverAsync(envelope);
        }
    }

    // Also marks the drain finished when the queue is empty, under the same lock, so a publish from a consumer's
    // background work either joins this drain or sees it finished and starts its own; it never lands in between.
    private bool TryDequeue(Drain drain, [NotNullWhen(true)] out InMemoryEnvelope? envelope)
    {
        lock (stateGate)
        {
            drain.IsRunning = queue.TryDequeue(out envelope);
            return drain.IsRunning;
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

        lock (stateGate)
        {
            deadLetters.Add(new InMemoryDeadLetter(failure.Message, subscription.ConsumerType, subscription.Queue, failure.Exception));
        }
    }

    private sealed class Drain
    {
        public bool IsRunning { get; set; } = true;
    }
}
