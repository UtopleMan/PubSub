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
    private readonly Dictionary<string, ITestContract> contracts = new()
    {
        ["A"] = new TestContract<A>(text => new A(text)),
        ["B"] = new TestContract<B>(text => new B(text)),
        ["B1"] = new TestContract<B1>(text => new B1(text)),
        ["B2"] = new TestContract<B2>(text => new B2(text)),
        ["C"] = new TestContract<C>(text => new C(text)),
        ["D"] = new TestContract<D>(text => new D(text)),
        ["X"] = new TestContract<X>(_ => new X(typeof(A))),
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

    /// <summary>Lets a scenario's name, such as A, stand for another contract, such as one per publish mode.</summary>
    public void MapContract(string contract, ITestContract testContract) => contracts[contract] = testContract;

    public Type ContractTypeOf(string contract) => ContractNamed(contract).Type;

    public Type ConsumerTypeOf(string contract) => ContractNamed(contract).ConsumerType;

    public void SubscribeConsumerOf(string contract) => Register(ContractNamed(contract).Subscribe);

    public void RegisterPublisherOf(string contract) => Register(ContractNamed(contract).Publish);

    public IReadOnlyList<object> RecordedAsPublished(string contract) => ContractNamed(contract).Published(Transport);

    public void ResolvePublisher(string contract, string publisherInterface) =>
        ContractNamed(contract).ResolvePublisher(Provider, publisherInterface);

    public Task PublishAsync(string contract, string text = "hello", string publisherInterface = "IPublish")
    {
        ITestContract testContract = ContractNamed(contract);
        object message = testContract.Sample(text);
        return CaptureAsync(message, () => testContract.PublishAsync(Provider, publisherInterface, message, timeout.Token));
    }

    public Task PublishMessageAsync<T>(T message) where T : class =>
        CaptureAsync(message, () => Provider.GetRequiredService<IPublish<T>>().PublishAsync(message, timeout.Token));

    public void Dispose()
    {
        provider?.Dispose();
        timeout.Dispose();
    }

    private ITestContract ContractNamed(string contract) =>
        contracts.TryGetValue(contract, out ITestContract? testContract)
            ? testContract
            : throw new ArgumentException($"No test contract named {contract}.", nameof(contract));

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
