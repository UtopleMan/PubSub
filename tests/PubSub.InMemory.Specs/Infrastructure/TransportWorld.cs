using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class TransportWorld : IDisposable
{
    private readonly List<Action<IPubSubBuilder>> registrations = [];
    private ServiceProvider? provider;

    public Recorder Recorder { get; } = new();

    public FollowUps FollowUps { get; } = new();

    public List<object> PublishedInstances { get; } = [];

    public IReadOnlyList<Delivery> HandledWhenPublishReturned { get; private set; } = [];

    public Exception? PublishFailure { get; private set; }

    public Exception? ConsumerFailure { get; private set; }

    public bool PublishedUndeserializableBody { get; private set; }

    public IReadOnlyList<InMemoryDeadLetter> DeadLetters => Transport.DeadLetters;

    private InMemoryTransport Transport => Provider.GetRequiredService<InMemoryTransport>();

    private ServiceProvider Provider => provider ??= Build();

    public void Register(Action<IPubSubBuilder> registration) => registrations.Add(registration);

    public void SubscribeConsumerOf(string contract) => Register(contract switch
    {
        "A" => b => b.Subscribe<A, ConsumerOf<A>>(),
        "B" => b => b.Subscribe<B, ConsumerOf<B>>(),
        "B1" => b => b.Subscribe<B1, ConsumerOf<B1>>(),
        "B2" => b => b.Subscribe<B2, ConsumerOf<B2>>(),
        "C" => b => b.Subscribe<C, ConsumerOf<C>>(),
        "D" => b => b.Subscribe<D, ConsumerOf<D>>(),
        _ => throw UnknownContract(contract),
    });

    public void SubscribeConsumerOf(string contract, IReadOnlyList<string> publishes)
    {
        SubscribeConsumerOf(contract);
        foreach (var followUp in publishes)
        {
            RegisterPublisherOf(followUp);
        }
        FollowUps.Add(ContractTypeOf(contract), publishes);
    }

    public void SubscribeFailingConsumerOf(string contract, IReadOnlyList<string> publishes)
    {
        SubscribeConsumerOf(contract, publishes);
        ConsumerFailure = new InvalidOperationException($"The consumer of {contract} failed.");
        FollowUps.FailWith(ContractTypeOf(contract), ConsumerFailure);
    }

    public void RegisterPublisherOf(string contract) => Register(contract switch
    {
        "B" => b => b.Publish<B>(),
        "B1" => b => b.Publish<B1>(),
        "B2" => b => b.Publish<B2>(),
        "C" => b => b.Publish<C>(),
        "D" => b => b.Publish<D>(),
        "X" => b => b.Publish<X>(),
        _ => throw UnknownContract(contract),
    });

    public Type ConsumerTypeOf(string contract) =>
        typeof(ConsumerOf<>).MakeGenericType(ContractTypeOf(contract));

    public string QueueOf(string contract)
    {
        var topic = PubSubTopicResolver.Resolve(ContractTypeOf(contract));
        return $"{topic.Exchange}.{topic.RoutingKey}.{ConsumerTypeOf(contract).FullName}";
    }

    private static Type ContractTypeOf(string contract) => contract switch
    {
        "A" => typeof(A),
        "B" => typeof(B),
        "B1" => typeof(B1),
        "B2" => typeof(B2),
        "C" => typeof(C),
        "D" => typeof(D),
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

    public Task PublishUndeserializableAsync(string contract)
    {
        PublishedUndeserializableBody = true;
        return contract switch
        {
            "A" => PublishAsync(new A(UndeserializableText.Value)),
            _ => throw UnknownContract(contract),
        };
    }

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
        services.AddSingleton(FollowUps);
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
