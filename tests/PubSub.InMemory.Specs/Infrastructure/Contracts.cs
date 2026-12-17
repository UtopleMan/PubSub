namespace PubSub.InMemory.Specs.Infrastructure;

[PubSubTopic("specs.a")]
public sealed record A(string Text, string? RoutingKey = null) : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey ?? PubSubTopicResolver.Resolve<A>().RoutingKey;
}

[PubSubTopic("specs.x")]
public sealed record X(Type Unserializable);
