namespace PubSub.TransportContracts;

// Each case has its own contracts and routing keys, so cases can't leak into each other on a shared broker.

[PubSubTopic("contracts.delivery", Exchange = TransportContractTests.EXCHANGE)]
public sealed record DeliveryContract(string Text);

[PubSubTopic("contracts.copy-per-consumer", Exchange = TransportContractTests.EXCHANGE)]
public sealed record CopyPerConsumerContract(string Text);

[PubSubTopic("contracts.competing", Exchange = TransportContractTests.EXCHANGE)]
public sealed record CompetingContract(string Text);

[PubSubTopic("contracts.broadcast", Exchange = TransportContractTests.EXCHANGE)]
public sealed record BroadcastContract(string Text);

[PubSubTopic("contracts.routed", Exchange = TransportContractTests.EXCHANGE)]
public sealed record RoutedContract(string Text, string? RoutingKey = null) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey ?? PubSubTopicResolver.Resolve<RoutedContract>().RoutingKey;
}

[PubSubTopic("contracts.dead-letter", Exchange = TransportContractTests.EXCHANGE)]
public sealed record DeadLetterContract(string Text);

[PubSubTopic("contracts.broadcast-drop", Exchange = TransportContractTests.EXCHANGE)]
public sealed record BroadcastDropContract(string Text);

[PubSubTopic("contracts.scope", Exchange = TransportContractTests.EXCHANGE)]
public sealed record ScopeContract(string Text);
