using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace PubSub.TransportContracts;

/// <summary>A dead letter in terms every transport can report.</summary>
public sealed record TransportDeadLetter(string Queue, string ConsumerType, string ExceptionType);

/// <summary>
/// The behaviour every transport must share, registered only through <see cref="IPubSubBuilder"/>. A subclass per
/// transport supplies the host, a way to wait until it is idle and its dead letters.
/// </summary>
public abstract class TransportContractTests : IDisposable
{
    public const string EXCHANGE = "pubsub.contracts";

    private const string COMPETING_QUEUE = "pubsub.contracts.competing";

    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));

    protected CancellationToken Cancellation => timeout.Token;

    /// <summary>Builds and starts a host whose services include <see cref="TransportContractServices.AddTransportContractFixtures"/>.</summary>
    protected abstract Task<IServiceProvider> StartAsync(Action<IPubSubBuilder> register, CancellationToken cancellationToken);

    /// <summary>Returns once every message published so far has been handled or dead-lettered.</summary>
    protected abstract Task SettleAsync(CancellationToken cancellationToken);

    protected abstract Task<IReadOnlyList<TransportDeadLetter>> DeadLettersAsync(CancellationToken cancellationToken);

    [Fact]
    public async Task A_published_message_is_delivered_to_its_consumer()
    {
        var services = await StartAsync(b => b.Publish<DeliveryContract>().Subscribe<DeliveryContract, DeliveryConsumer>(), Cancellation);

        await services.GetRequiredService<IPublish<DeliveryContract>>().PublishAsync(new DeliveryContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).MessagesHandledBy<DeliveryConsumer>().ShouldBe([new DeliveryContract("hello")]);
    }

    [Fact]
    public async Task Two_consumers_of_a_contract_each_receive_it_once()
    {
        var services = await StartAsync(b => b
            .Publish<CopyPerConsumerContract>()
            .Subscribe<CopyPerConsumerContract, FirstCopyConsumer>()
            .Subscribe<CopyPerConsumerContract, SecondCopyConsumer>(), Cancellation);

        await services.GetRequiredService<IPublish<CopyPerConsumerContract>>().PublishAsync(new CopyPerConsumerContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).MessagesHandledBy<FirstCopyConsumer>().ShouldBe([new CopyPerConsumerContract("hello")]);
        Recorder(services).MessagesHandledBy<SecondCopyConsumer>().ShouldBe([new CopyPerConsumerContract("hello")]);
    }

    [Fact]
    public async Task Consumers_sharing_a_queue_name_compete_and_one_receives_it()
    {
        var services = await StartAsync(b => b
            .Publish<CompetingContract>()
            .Subscribe<CompetingContract, FirstCompetingConsumer>(COMPETING_QUEUE)
            .Subscribe<CompetingContract, SecondCompetingConsumer>(COMPETING_QUEUE), Cancellation);

        await services.GetRequiredService<IPublish<CompetingContract>>().PublishAsync(new CompetingContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).Deliveries.Select(d => d.Message).ShouldBe([new CompetingContract("hello")]);
    }

    [Fact]
    public async Task Each_broadcast_subscription_receives_it_once()
    {
        var services = await StartAsync(b => b
            .Publish<BroadcastContract>()
            .SubscribeBroadcast<BroadcastContract, FirstBroadcastConsumer>()
            .SubscribeBroadcast<BroadcastContract, SecondBroadcastConsumer>(), Cancellation);

        await services.GetRequiredService<IPublish<BroadcastContract>>().PublishAsync(new BroadcastContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).MessagesHandledBy<FirstBroadcastConsumer>().ShouldBe([new BroadcastContract("hello")]);
        Recorder(services).MessagesHandledBy<SecondBroadcastConsumer>().ShouldBe([new BroadcastContract("hello")]);
    }

    [Fact]
    public async Task A_message_published_under_another_routing_key_misses_a_consumer_bound_to_the_static_key()
    {
        var services = await StartAsync(b => b.Publish<RoutedContract>().Subscribe<RoutedContract, RoutedConsumer>(), Cancellation);
        var publisher = services.GetRequiredService<IPublish<RoutedContract>>();

        await publisher.PublishAsync(new RoutedContract("elsewhere", "contracts.routed.elsewhere"), Cancellation);
        await publisher.PublishAsync(new RoutedContract("static"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).MessagesHandledBy<RoutedConsumer>().ShouldBe([new RoutedContract("static")]);
    }

    [Fact]
    public async Task A_throwing_consumer_dead_letters_the_message_with_its_queue_consumer_type_and_exception_type()
    {
        var services = await StartAsync(b => b.Publish<DeadLetterContract>().Subscribe<DeadLetterContract, FailingConsumer>(), Cancellation);

        await services.GetRequiredService<IPublish<DeadLetterContract>>().PublishAsync(new DeadLetterContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        (await DeadLettersAsync(Cancellation)).ShouldBe(
        [
            new TransportDeadLetter(
                "pubsub.contracts.contracts.dead-letter.PubSub.TransportContracts.FailingConsumer",
                "PubSub.TransportContracts.FailingConsumer",
                "System.InvalidOperationException"),
        ]);
    }

    [Fact]
    public async Task A_throwing_broadcast_consumer_drops_the_message_with_no_dead_letter()
    {
        var services = await StartAsync(b => b
            .Publish<BroadcastDropContract>()
            .SubscribeBroadcast<BroadcastDropContract, FailingBroadcastConsumer>(), Cancellation);

        await services.GetRequiredService<IPublish<BroadcastDropContract>>().PublishAsync(new BroadcastDropContract("hello"), Cancellation);
        await SettleAsync(Cancellation);

        Recorder(services).MessagesHandledBy<FailingBroadcastConsumer>().ShouldBe([new BroadcastDropContract("hello")]);
        (await DeadLettersAsync(Cancellation)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Each_delivery_resolves_its_consumer_from_a_new_scope()
    {
        var services = await StartAsync(b => b.Publish<ScopeContract>().Subscribe<ScopeContract, ScopeConsumer>(), Cancellation);
        var publisher = services.GetRequiredService<IPublish<ScopeContract>>();

        await publisher.PublishAsync(new ScopeContract("first"), Cancellation);
        await publisher.PublishAsync(new ScopeContract("second"), Cancellation);
        await SettleAsync(Cancellation);

        var scopes = Recorder(services).Deliveries.Select(d => d.Scope).ToList();
        scopes.Count.ShouldBe(2);
        scopes.ShouldBeUnique();
    }

    public void Dispose()
    {
        timeout.Dispose();
        GC.SuppressFinalize(this);
    }

    private static ContractRecorder Recorder(IServiceProvider services) => services.GetRequiredService<ContractRecorder>();
}
