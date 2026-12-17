using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class TransportWorld : IDisposable
{
    private readonly List<Action<IPubSubBuilder>> registrations = [];
    private readonly Dictionary<string, Type> modeContracts = [];
    private ServiceProvider? provider;

    public Recorder Recorder { get; } = new();

    public List<object> PublishedInstances { get; } = [];

    public IReadOnlyList<Delivery> HandledWhenPublishReturned { get; private set; } = [];

    public Exception? PublishFailure { get; private set; }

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

    public void SubscribeModeContract(string mode, string contract)
    {
        modeContracts[contract] = mode switch
        {
            "ConfirmPerMessage" => SubscribeRecordingConsumerOf<ConfirmPerMessageA>(),
            "Batched" => SubscribeRecordingConsumerOf<BatchedA>(),
            "FireAndForget" => SubscribeRecordingConsumerOf<FireAndForgetA>(),
            _ => throw new ArgumentException($"No publish mode named {mode}.", nameof(mode)),
        };
    }

    public object ResolvePublisher(string publisherInterface) =>
        Provider.GetRequiredService(PublisherTypeOf(publisherInterface));

    public Task PublishThroughAsync(string contract, string publisherInterface)
    {
        var message = Activator.CreateInstance(modeContracts[contract], "hello")!;
        return CaptureAsync(message, () => (Task)PublisherTypeOf(publisherInterface)
            .GetMethod("PublishAsync")!
            .Invoke(ResolvePublisher(publisherInterface), [message, CancellationToken.None])!);
    }

    public Type ConsumerTypeOf(string contract) => contract switch
    {
        _ when modeContracts.TryGetValue(contract, out var contractType) =>
            typeof(RecordingConsumer<>).MakeGenericType(contractType),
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

    public Task PublishAsync<T>(T message) where T : class =>
        CaptureAsync(message, () => Provider.GetRequiredService<IPublish<T>>().PublishAsync(message));

    private async Task CaptureAsync(object message, Func<Task> publish)
    {
        PublishedInstances.Add(message);
        try
        {
            await publish();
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

    private Type SubscribeRecordingConsumerOf<T>() where T : class
    {
        Register(b => b.Publish<T>().Subscribe<T, RecordingConsumer<T>>());
        return typeof(T);
    }

    private Type PublisherTypeOf(string publisherInterface)
    {
        var open = publisherInterface.IndexOf('<');
        var contract = publisherInterface[(open + 1)..^1];
        var contractType = modeContracts.GetValueOrDefault(contract) ?? throw UnknownContract(contract);
        var publisherType = publisherInterface[..open] switch
        {
            "IPublish" => typeof(IPublish<>),
            "IBatchPublish" => typeof(IBatchPublish<>),
            "IFireAndForgetPublish" => typeof(IFireAndForgetPublish<>),
            _ => throw new ArgumentException($"No publisher interface named {publisherInterface}.", nameof(publisherInterface)),
        };
        return publisherType.MakeGenericType(contractType);
    }

    private static ArgumentException UnknownContract(string contract) =>
        new($"No test contract or consumer for {contract}.", nameof(contract));
}
