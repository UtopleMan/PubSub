namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class PublishModeWorld(TransportWorld transport)
{
    private readonly Dictionary<string, ITestContract> contractsByMode = new()
    {
        ["ConfirmPerMessage"] = new TestContract<ConfirmPerMessageA>(text => new ConfirmPerMessageA(text)),
        ["Batched"] = new TestContract<BatchedA>(text => new BatchedA(text)),
        ["FireAndForget"] = new TestContract<FireAndForgetA>(text => new FireAndForgetA(text)),
    };

    public void SubscribeModeContract(string mode, string contract)
    {
        if (!contractsByMode.TryGetValue(mode, out ITestContract? testContract))
        {
            throw new ArgumentException($"No publish mode named {mode}.", nameof(mode));
        }
        transport.MapContract(contract, testContract);
        transport.RegisterPublisherOf(contract);
        transport.SubscribeConsumerOf(contract);
    }

    public void ResolvePublisher(string publisherInterface)
    {
        (string name, string contract) = Parse(publisherInterface);
        transport.ResolvePublisher(contract, name);
    }

    public Task PublishThroughAsync(string contract, string publisherInterface) =>
        transport.PublishAsync(contract, publisherInterface: Parse(publisherInterface).Name);

    // "IBatchPublish<A>" is the interface name and the contract it publishes.
    private static (string Name, string Contract) Parse(string publisherInterface)
    {
        int open = publisherInterface.IndexOf('<');
        return (publisherInterface[..open], publisherInterface[(open + 1)..^1]);
    }
}
