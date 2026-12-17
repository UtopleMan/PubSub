using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class TransportWorld : IDisposable
{
    private readonly List<Action<IPubSubBuilder>> registrations = [];
    private ServiceProvider? provider;

    public Recorder Recorder { get; } = new();

    public List<object> PublishedInstances { get; } = [];

    public IReadOnlyList<Delivery> HandledWhenPublishReturned { get; private set; } = [];

    public Exception? PublishFailure { get; private set; }

    public IReadOnlyList<InMemoryDeadLetter> DeadLetters => Transport.DeadLetters;

    private InMemoryTransport Transport => Provider.GetRequiredService<InMemoryTransport>();

    private ServiceProvider Provider => provider ??= Build();

    public void Register(Action<IPubSubBuilder> registration) => registrations.Add(registration);

    public void SubscribeConsumerOf(string contract) => Register(contract switch
    {
        "A" => b => b.Subscribe<A, ConsumerOfA>(),
        _ => throw UnknownContract(contract),
    });

    public void RegisterPublisherOf(string contract) => Register(contract switch
    {
        "X" => b => b.Publish<X>(),
        _ => throw UnknownContract(contract),
    });

    public Type ConsumerTypeOf(string contract) => contract switch
    {
        "A" => typeof(ConsumerOfA),
        _ => throw UnknownContract(contract),
    };

    public IReadOnlyList<object> RecordedAsPublished(string contract) => contract switch
    {
        "A" => Transport.Published<A>(),
        _ => throw UnknownContract(contract),
    };

    public Task PublishAsync(string contract) => contract switch
    {
        "A" => PublishAsync(new A("hello")),
        "X" => PublishAsync(new X(typeof(A))),
        _ => throw UnknownContract(contract),
    };

    public async Task PublishAsync<T>(T message) where T : class
    {
        PublishedInstances.Add(message);
        try
        {
            await Provider.GetRequiredService<IPublish<T>>().PublishAsync(message);
        }
        catch (Exception exception)
        {
            PublishFailure = exception;
        }
        HandledWhenPublishReturned = Recorder.Deliveries;
    }

    public void Dispose() => provider?.Dispose();

    private ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Recorder);
        services.AddScoped<ScopedDependency>();
        services.AddPubSubInMemory(b =>
        {
            b.Publish<A>();
            foreach (var registration in registrations)
            {
                registration(b);
            }
        });
        return services.BuildServiceProvider();
    }

    private static ArgumentException UnknownContract(string contract) =>
        new($"No test contract or consumer for {contract}.", nameof(contract));
}
