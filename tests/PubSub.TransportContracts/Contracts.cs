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

[PubSubTopic("contracts.star.*", Exchange = TransportContractTests.EXCHANGE)]
public sealed record StarContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

[PubSubTopic("contracts.hash.#", Exchange = TransportContractTests.EXCHANGE)]
public sealed record HashContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

[PubSubTopic("contracts.inner.#.end", Exchange = TransportContractTests.EXCHANGE)]
public sealed record InnerHashContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

[PubSubTopic("contracts.literal.a*", Exchange = TransportContractTests.EXCHANGE)]
public sealed record LiteralWildcardContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

// The three share a shape, so one published body deserializes as any of them, as a message does for every queue a
// topic exchange routes it to.

[PubSubTopic("contracts.bindings.exact", Exchange = TransportContractTests.EXCHANGE)]
public sealed record ExactBindingContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

[PubSubTopic("contracts.bindings.*", Exchange = TransportContractTests.EXCHANGE)]
public sealed record StarBindingContract(string Text, string RoutingKey);

[PubSubTopic("contracts.bindings.#", Exchange = TransportContractTests.EXCHANGE)]
public sealed record HashBindingContract(string Text, string RoutingKey);

// Bare "#" and "*" bindings would catch every other case's messages, so these get an exchange of their own.

[PubSubTopic("#", Exchange = TransportContractTests.EMPTY_KEY_EXCHANGE)]
public sealed record EmptyKeyContract(string Text, string RoutingKey) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey;
}

[PubSubTopic("*", Exchange = TransportContractTests.EMPTY_KEY_EXCHANGE)]
public sealed record OneWordContract(string Text, string RoutingKey);
