using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory;

/// <summary>Registers the in-memory transport: for tests only, single process and not durable.</summary>
public static class InMemoryPubSubServiceCollectionExtensions
{
    /// <summary>
    /// Register the in-memory transport and run <paramref name="configure"/> against it. Delivery works as soon as
    /// the container is built, and a publish returns only once its consumers have handled the message.
    /// </summary>
    public static IServiceCollection AddPubSubInMemory(this IServiceCollection services, Action<IPubSubBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        var builder = new InMemoryPubSubBuilder(services);
        configure(builder);

        services.AddSingleton(sp => new InMemoryTransport(sp, builder.Subscriptions));
        return services;
    }
}
