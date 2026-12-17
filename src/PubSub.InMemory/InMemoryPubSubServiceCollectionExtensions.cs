using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace PubSub.InMemory;

/// <summary>Registers the in-memory transport: for tests only, single process and not durable.</summary>
public static class InMemoryPubSubServiceCollectionExtensions
{
    private const string TRANSPORT = "InMemory";

    /// <summary>
    /// Register the in-memory transport and run <paramref name="configure"/> against it. Delivery works as soon as
    /// the container is built, and a publish returns only once its consumers have handled the message.
    /// </summary>
    public static IServiceCollection AddPubSubInMemory(this IServiceCollection services, Action<IPubSubBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        ClaimForInMemory(services);

        var builder = new InMemoryPubSubBuilder(services);
        configure(builder);

        services.TryAddSingleton(sp => new InMemoryTransport(sp, [.. sp.GetServices<InMemorySubscription>()]));
        return services;
    }

    private static void ClaimForInMemory(IServiceCollection services)
    {
        var claimed = services
            .Where(d => d.ServiceType == typeof(PubSubTransportMarker) && !d.IsKeyedService)
            .Select(d => d.ImplementationInstance)
            .OfType<PubSubTransportMarker>()
            .FirstOrDefault();
        if (claimed is not null && claimed.Transport != TRANSPORT)
        {
            throw new InvalidOperationException(
                $"The {claimed.Transport} transport is already registered; a service collection takes one transport.");
        }
        services.TryAddSingleton(new PubSubTransportMarker(TRANSPORT));
    }
}
