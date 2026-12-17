namespace PubSub;

/// <summary>
/// Which transport claimed a service collection. Each <c>AddPubSub*</c> call registers one and throws if another
/// transport's is already there, so a host can't silently publish to the wrong transport.
/// </summary>
/// <param name="Transport">The name of the transport that claimed the collection.</param>
public sealed record PubSubTransportMarker(string Transport);
