namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class DeadLetterWorld(TransportWorld transport, CascadeWorld cascade)
{
    public Exception? ConsumerFailure { get; private set; }

    public bool PublishedUndeserializableBody { get; private set; }

    public void SubscribeFailingConsumerOf(string contract, IReadOnlyList<string> publishes)
    {
        cascade.SubscribeConsumerOf(contract, publishes);
        ConsumerFailure = new InvalidOperationException($"The consumer of {contract} failed.");
        transport.FollowUps.FailWith(transport.ContractTypeOf(contract), ConsumerFailure);
    }

    public Task PublishUndeserializableAsync(string contract)
    {
        PublishedUndeserializableBody = true;
        return transport.PublishAsync(TransportWorld.SampleOf(transport.ContractTypeOf(contract), UndeserializableText.Value));
    }

    public string QueueOf(string contract) =>
        PubSubTopicResolver.ResolveQueueName(
            PubSubTopicResolver.Resolve(transport.ContractTypeOf(contract)), transport.ConsumerTypeOf(contract));
}
