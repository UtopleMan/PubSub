using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace PubSub.RabbitMQ;

public static class PubSubRabbitMqServiceCollectionExtensions
{
    private const string TRANSPORT = "RabbitMQ";

    public static IServiceCollection AddPubSubRabbitMq(
        this IServiceCollection services,
        PubSubRabbitMqOptions options,
        Action<PubSubRabbitMqBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configure);
        ClaimForRabbitMq(services);

        services.TryAddSingleton(options);
        services.TryAddSingleton<PubSubConnectionProvider>();
        services.TryAddSingleton(sp => sp.GetRequiredService<PubSubConnectionProvider>());

        services.TryAddSingleton<IConnection>(sp =>
            sp.GetRequiredService<PubSubConnectionProvider>()
              .GetOrOpenAsync(CancellationToken.None).AsTask().GetAwaiter().GetResult());

        var builder = new PubSubRabbitMqBuilder(services);
        configure(builder);

        services.AddSingleton(new PubSubRegistrationSnapshot(
            builder.Publishers.ToArray(),
            builder.Consumers.ToArray()));
        services.AddHostedService<PubSubRabbitMqHostedService>();

        return services;
    }

    private static void ClaimForRabbitMq(IServiceCollection services)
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

internal sealed record PubSubRegistrationSnapshot(
    IReadOnlyList<PubSubPublisherRegistration> Publishers,
    IReadOnlyList<PubSubConsumerRegistration> Consumers);
