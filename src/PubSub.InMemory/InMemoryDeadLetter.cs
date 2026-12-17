namespace PubSub.InMemory;

/// <summary>
/// A failed <c>Subscribe</c> delivery: the message (the consumer's copy, or the raw body when it could not be
/// deserialized), the consumer that failed it, its queue and the original exception.
/// </summary>
public sealed record InMemoryDeadLetter(object Message, Type ConsumerType, string Queue, Exception Exception);
