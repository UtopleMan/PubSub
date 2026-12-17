using Microsoft.Extensions.DependencyInjection;
using PubSub.RabbitMQ;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class TransportRegistrationWorld
{
    public Exception? RegistrationFailure { get; private set; }

    public void AddTransports(params string[] transports)
    {
        var services = new ServiceCollection();
        try
        {
            foreach (var transport in transports)
            {
                Add(services, transport);
            }
        }
        catch (InvalidOperationException exception)
        {
            RegistrationFailure = exception;
        }
    }

    private static void Add(IServiceCollection services, string transport)
    {
        switch (transport)
        {
            case "in-memory":
                services.AddPubSubInMemory(b => b.Publish<A>());
                break;
            case "RabbitMQ":
                services.AddPubSubRabbitMq(new PubSubRabbitMqOptions(), b => b.Publish<A>());
                break;
            default:
                throw new ArgumentException($"No transport named {transport}.", nameof(transport));
        }
    }
}
