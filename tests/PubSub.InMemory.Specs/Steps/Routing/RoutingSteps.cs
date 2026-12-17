using PubSub.InMemory.Specs.Infrastructure;
using Reqnroll;
using Shouldly;

namespace PubSub.InMemory.Specs.Steps.Routing;

[Binding]
public sealed class RoutingSteps(RoutingWorld routing, TransportWorld world)
{
    [Given("two consumers of {word}")]
    public void GivenTwoConsumersOf(string contract) => routing.SubscribeTwoConsumers(contract);

    [Given("two consumers of {word} sharing one queue name")]
    public void GivenTwoConsumersSharingOneQueueName(string contract) => routing.SubscribeTwoConsumersSharingAQueue(contract);

    [Given("two broadcast registrations for {word}")]
    public void GivenTwoBroadcastRegistrationsFor(string contract) => routing.SubscribeBroadcastTwice(contract);

    [Given("a broadcast consumer of {word} that throws")]
    public void GivenABroadcastConsumerThatThrows(string contract) => routing.SubscribeThrowingBroadcast(contract);

    [When("an {word} whose routing key provider returns another key is published")]
    public Task WhenPublishedUnderAnotherRoutingKey(string contract) => routing.PublishUnderAnotherRoutingKeyAsync(contract);

    [Then("the consumer of {word} does not run")]
    public void ThenTheConsumerDoesNotRun(string contract) =>
        world.Recorder.Deliveries.ShouldNotContain(d => d.ConsumerType == world.ConsumerTypeOf(contract));

    [Then("each registration handles {word} once")]
    public void ThenEachRegistrationHandlesOnce(string contract)
    {
        var published = world.PublishedInstances.ShouldHaveSingleItem();
        world.Recorder.Deliveries.ShouldAllBe(d => d.Message.Equals(published));
        world.Recorder.Deliveries.Select(d => d.ConsumerType).ShouldBe(routing.RegisteredConsumers, ignoreOrder: true);
    }

    [Then("only the first registered consumer handles {word}")]
    public void ThenOnlyTheFirstRegisteredConsumerHandles(string contract)
    {
        var published = world.PublishedInstances.ShouldHaveSingleItem();
        var delivery = world.Recorder.Deliveries.ShouldHaveSingleItem();
        delivery.ConsumerType.ShouldBe(routing.RegisteredConsumers[0]);
        delivery.Message.ShouldBe(published);
    }

    [Then("PublishAsync completes")]
    public void ThenPublishAsyncCompletes() => world.PublishFailure.ShouldBeNull();

    [Then("there are no dead letters")]
    public void ThenThereAreNoDeadLetters() => world.DeadLetters.ShouldBeEmpty();
}
