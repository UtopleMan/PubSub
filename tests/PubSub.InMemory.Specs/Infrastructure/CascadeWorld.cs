namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class CascadeWorld(TransportWorld transport)
{
    public void SubscribeConsumerOf(string contract, IReadOnlyList<string> publishes)
    {
        transport.SubscribeConsumerOf(contract);
        foreach (string followUp in publishes)
        {
            transport.RegisterPublisherOf(followUp);
        }
        transport.FollowUps.Add(transport.ContractTypeOf(contract), publishes);
    }
}
