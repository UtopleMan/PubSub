namespace PubSub;

/// <summary>The registration calls every transport accepts, so one registration extension serves production and tests.</summary>
public interface IPubSubBuilder
{
    /// <summary>Register the publisher interface that contract <typeparamref name="T"/>'s publish mode selects.</summary>
    IPubSubBuilder Publish<T>() where T : class;

    /// <summary>
    /// Subscribe <typeparamref name="TConsumer"/> to contract <typeparamref name="T"/>. Registrations sharing
    /// <paramref name="queueName"/> compete for each message; a null override defers to the consumer's attributes.
    /// </summary>
    IPubSubBuilder Subscribe<T, TConsumer>(
        string? queueName = null, int? concurrencyOverride = null, int? prefetchOverride = null)
        where T : class
        where TConsumer : class, ISubscribeTo<T>;

    /// <summary>Give every process its own copy of each message; a failed one is dropped, not dead-lettered.</summary>
    IPubSubBuilder SubscribeBroadcast<T, TConsumer>()
        where T : class
        where TConsumer : class, ISubscribeTo<T>;
}
