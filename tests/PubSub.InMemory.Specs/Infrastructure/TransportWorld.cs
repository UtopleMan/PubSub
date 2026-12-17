using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

/// <summary>
/// The host every topic's world shares: the registrations, the container built from them, the test contracts by
/// name, and what a publish through the seam returned.
/// </summary>
public sealed class TransportWorld : IDisposable
{
    private readonly List<Action<IPubSubBuilder>> registrations = [];
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
    private readonly Dictionary<string, Type> contracts = new()
    {
        ["A"] = typeof(A),
        ["B"] = typeof(B),
        ["B1"] = typeof(B1),
        ["B2"] = typeof(B2),
        ["C"] = typeof(C),
        ["D"] = typeof(D),
        ["X"] = typeof(X),
    };
    private ServiceProvider? provider;

    public Recorder Recorder { get; } = new();

    public FollowUps FollowUps { get; } = new();

    public List<object> PublishedInstances { get; } = [];

    public IReadOnlyList<Delivery> HandledWhenPublishReturned { get; private set; } = [];

    public Exception? PublishFailure { get; private set; }

    public IReadOnlyList<InMemoryDeadLetter> DeadLetters => Transport.DeadLetters;

    private InMemoryTransport Transport => Provider.GetRequiredService<InMemoryTransport>();

    private ServiceProvider Provider => provider ??= Build();

    public void Register(Action<IPubSubBuilder> registration) => registrations.Add(registration);

    /// <summary>Lets a scenario's name, such as A, stand for another contract type, such as one per publish mode.</summary>
    public void MapContract(string contract, Type contractType) => contracts[contract] = contractType;

    public Type ContractTypeOf(string contract) =>
        contracts.TryGetValue(contract, out Type? contractType)
            ? contractType
            : throw new ArgumentException($"No test contract named {contract}.", nameof(contract));

    public Type ConsumerTypeOf(string contract) =>
        typeof(ConsumerOf<>).MakeGenericType(ContractTypeOf(contract));

    public void SubscribeConsumerOf(string contract)
    {
        Type contractType = ContractTypeOf(contract);
        Register(b => typeof(IPubSubBuilder).GetMethod(nameof(IPubSubBuilder.Subscribe))!
            .MakeGenericMethod(contractType, ConsumerTypeOf(contract))
            .Invoke(b, [null, null, null]));
    }

    public void RegisterPublisherOf(string contract)
    {
        Type contractType = ContractTypeOf(contract);
        Register(b => typeof(IPubSubBuilder).GetMethod(nameof(IPubSubBuilder.Publish))!
            .MakeGenericMethod(contractType)
            .Invoke(b, []));
    }

    public IReadOnlyList<object> RecordedAsPublished(string contract) =>
        [.. Transport.Published<object>().Where(m => m.GetType() == ContractTypeOf(contract))];

    public object ResolvePublisher(Type publisherType) => Provider.GetRequiredService(publisherType);

    public Task PublishAsync(string contract) => PublishAsync(SampleOf(ContractTypeOf(contract), "hello"));

    public Task PublishAsync(object message) =>
        PublishThroughAsync(message, typeof(IPublish<>).MakeGenericType(message.GetType()));

    public Task PublishThroughAsync(object message, Type publisherType) =>
        CaptureAsync(message, () => (Task)publisherType
            .GetMethod("PublishAsync")!
            .Invoke(ResolvePublisher(publisherType), [message, timeout.Token])!);

    public static object SampleOf(Type contractType, string text) =>
        contractType == typeof(X) ? new X(typeof(A))
        : contractType == typeof(A) ? new A(text)
        : Activator.CreateInstance(contractType, text)!;

    public void Dispose()
    {
        provider?.Dispose();
        timeout.Dispose();
    }

    private async Task CaptureAsync(object message, Func<Task> publish)
    {
        PublishedInstances.Add(message);
        try
        {
            await publish();
        }
        // The scenario asserts on whatever the publish threw, so every exception is captured rather than thrown.
        catch (Exception exception)
        {
            PublishFailure = exception;
        }
        HandledWhenPublishReturned = Recorder.Deliveries;
    }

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
}
