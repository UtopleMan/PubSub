namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class PublishModeWorld(TransportWorld transport)
{
    private readonly Dictionary<string, Type> contractsByMode = new()
    {
        ["ConfirmPerMessage"] = typeof(ConfirmPerMessageA),
        ["Batched"] = typeof(BatchedA),
        ["FireAndForget"] = typeof(FireAndForgetA),
    };

    private readonly Dictionary<string, Type> publisherInterfaces = new()
    {
        ["IPublish"] = typeof(IPublish<>),
        ["IBatchPublish"] = typeof(IBatchPublish<>),
        ["IFireAndForgetPublish"] = typeof(IFireAndForgetPublish<>),
    };

    public void SubscribeModeContract(string mode, string contract)
    {
        if (!contractsByMode.TryGetValue(mode, out Type? contractType))
        {
            throw new ArgumentException($"No publish mode named {mode}.", nameof(mode));
        }
        transport.MapContract(contract, contractType);
        transport.RegisterPublisherOf(contract);
        transport.SubscribeConsumerOf(contract);
    }

    public object ResolvePublisher(string publisherInterface) => transport.ResolvePublisher(PublisherTypeOf(publisherInterface));

    public Task PublishThroughAsync(string contract, string publisherInterface) =>
        transport.PublishThroughAsync(
            TransportWorld.SampleOf(transport.ContractTypeOf(contract), "hello"), PublisherTypeOf(publisherInterface));

    private Type PublisherTypeOf(string publisherInterface)
    {
        int open = publisherInterface.IndexOf('<');
        string contract = publisherInterface[(open + 1)..^1];
        if (!publisherInterfaces.TryGetValue(publisherInterface[..open], out Type? publisherType))
        {
            throw new ArgumentException($"No publisher interface named {publisherInterface}.", nameof(publisherInterface));
        }
        return publisherType.MakeGenericType(transport.ContractTypeOf(contract));
    }
}
