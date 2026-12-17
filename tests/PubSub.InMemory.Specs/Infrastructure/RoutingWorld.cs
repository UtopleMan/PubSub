namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class RoutingWorld(TransportWorld transport)
{
    private const string SHARED_QUEUE = "specs.a.shared";

    private readonly List<Type> registeredConsumers = [];

    public IReadOnlyList<Type> RegisteredConsumers => registeredConsumers;

    public void SubscribeTwoConsumers(string contract, string? queueName = null)
    {
        RequireA(contract);
        Subscribe<ConsumerOfA>(b => b.Subscribe<A, ConsumerOfA>(queueName));
        Subscribe<SecondConsumerOfA>(b => b.Subscribe<A, SecondConsumerOfA>(queueName));
    }

    public void SubscribeTwoConsumersSharingAQueue(string contract) => SubscribeTwoConsumers(contract, SHARED_QUEUE);

    public void SubscribeBroadcastTwice(string contract)
    {
        RequireA(contract);
        Subscribe<ConsumerOfA>(b => b.SubscribeBroadcast<A, ConsumerOfA>());
        Subscribe<ConsumerOfA>(b => b.SubscribeBroadcast<A, ConsumerOfA>());
    }

    public void SubscribeThrowingBroadcast(string contract)
    {
        RequireA(contract);
        Subscribe<ThrowingConsumerOfA>(b => b.SubscribeBroadcast<A, ThrowingConsumerOfA>());
    }

    public Task PublishUnderAnotherRoutingKeyAsync(string contract)
    {
        RequireA(contract);
        return transport.PublishAsync(new A("hello", "specs.elsewhere"));
    }

    private void Subscribe<TConsumer>(Action<IPubSubBuilder> registration)
    {
        registeredConsumers.Add(typeof(TConsumer));
        transport.Register(registration);
    }

    private static void RequireA(string contract)
    {
        if (contract != "A")
        {
            throw new ArgumentException($"No routing consumers for {contract}.", nameof(contract));
        }
    }
}
