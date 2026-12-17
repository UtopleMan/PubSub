namespace PubSub.InMemory.Specs.Infrastructure;

[PubSubTopic("specs.a")]
public sealed record A(string Text);

[PubSubTopic("specs.x")]
public sealed record X(Type Unserializable);
