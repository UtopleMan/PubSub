using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class TransportWorld : IDisposable
{
    private readonly List<Action<IPubSubBuilder>> registrations = [];
    private readonly Dictionary<string, Type> modeContracts = [];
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

    public Type ConsumerTypeOf(string contract) =>
        typeof(ConsumerOf<>).MakeGenericType(ContractTypeOf(contract));

    public string QueueOf(string contract)
    {
        var topic = PubSubTopicResolver.Resolve(ContractTypeOf(contract));
        return $"{topic.Exchange}.{topic.RoutingKey}.{ConsumerTypeOf(contract).FullName}";
    }

    public Type ContractTypeOf(string contract) => contract switch
    {
        _ when modeContracts.TryGetValue(contract, out var modeContract) => modeContract,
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

    private Type SubscribeRecordingConsumerOf<T>() where T : class
    {
        Register(b => b.Publish<T>().Subscribe<T, ConsumerOf<T>>());
        return typeof(T);
    }

    private Type PublisherTypeOf(string publisherInterface)
    {
        var open = publisherInterface.IndexOf('<');
        var contract = publisherInterface[(open + 1)..^1];
        var contractType = ContractTypeOf(contract);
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
