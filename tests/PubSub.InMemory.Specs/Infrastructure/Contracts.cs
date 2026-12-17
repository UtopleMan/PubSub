using System.Text.Json.Serialization;

namespace PubSub.InMemory.Specs.Infrastructure;

[PubSubTopic("specs.a")]
public sealed record A([property: JsonConverter(typeof(UndeserializableText))] string Text, string? RoutingKey = null)
    : IRoutingKeyProvider
{
    public string GetRoutingKey() => RoutingKey ?? PubSubTopicResolver.Resolve<A>().RoutingKey;
}

[PubSubTopic("specs.b")]
public sealed record B(string Text);

[PubSubTopic("specs.b1")]
public sealed record B1(string Text);

[PubSubTopic("specs.b2")]
public sealed record B2(string Text);

[PubSubTopic("specs.c")]
public sealed record C(string Text);

[PubSubTopic("specs.d")]
public sealed record D(string Text);

[PubSubTopic("specs.x")]
public sealed record X(Type Unserializable);
