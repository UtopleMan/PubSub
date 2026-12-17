namespace PubSub.InMemory;

internal sealed record InMemoryEnvelope(string Exchange, string RoutingKey, byte[] Body);
