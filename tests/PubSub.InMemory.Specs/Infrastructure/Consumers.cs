namespace PubSub.InMemory.Specs.Infrastructure;

public sealed record Delivery(Type ConsumerType, object Message, object? ScopedDependency = null);

public sealed class Recorder
{
    private readonly Lock gate = new();
    private readonly List<Delivery> deliveries = [];

    public IReadOnlyList<Delivery> Deliveries
    {
        get
        {
            lock (gate)
            {
                return [.. deliveries];
            }
        }
    }

    public void Record(Delivery delivery)
    {
        lock (gate)
        {
            deliveries.Add(delivery);
        }
    }
}

public sealed class ScopedDependency;

public sealed class ConsumerOfA(Recorder recorder) : ISubscribeTo<A>
{
    public Task Handle(A message, CancellationToken cancellationToken)
    {
        recorder.Record(new Delivery(typeof(ConsumerOfA), message));
        return Task.CompletedTask;
    }
}

public sealed class SecondConsumerOfA(Recorder recorder) : ISubscribeTo<A>
{
    public Task Handle(A message, CancellationToken cancellationToken)
    {
        recorder.Record(new Delivery(typeof(SecondConsumerOfA), message));
        return Task.CompletedTask;
    }
}

public sealed class ThrowingConsumerOfA(Recorder recorder) : ISubscribeTo<A>
{
    public Task Handle(A message, CancellationToken cancellationToken)
    {
        recorder.Record(new Delivery(typeof(ThrowingConsumerOfA), message));
        throw new InvalidOperationException($"{nameof(ThrowingConsumerOfA)} fails on purpose.");
    }
}

public sealed class ConsumerOfAWithScopedDependency(Recorder recorder, ScopedDependency dependency) : ISubscribeTo<A>
{
    public Task Handle(A message, CancellationToken cancellationToken)
    {
        recorder.Record(new Delivery(typeof(ConsumerOfAWithScopedDependency), message, dependency));
        return Task.CompletedTask;
    }
}
