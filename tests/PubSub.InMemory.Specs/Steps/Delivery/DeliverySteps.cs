using PubSub.InMemory.Specs.Infrastructure;
using Reqnroll;
using Shouldly;

namespace PubSub.InMemory.Specs.Steps.Delivery;

[Binding]
public sealed class DeliverySteps(TransportWorld world)
{
    [Given("a consumer of {word}")]
    public void GivenAConsumerOf(string contract) => world.SubscribeConsumerOf(contract);

    [Given("no registration for {word}")]
    public void GivenNoRegistrationFor(string contract)
    {
    }

    [Given("a contract {word} that can't be serialized")]
    public void GivenAContractThatCantBeSerialized(string contract) => world.RegisterPublisherOf(contract);

    [Given("a consumer with a scoped dependency")]
    public void GivenAConsumerWithAScopedDependency() =>
        world.Register(b => b.Subscribe<A, ConsumerOfAWithScopedDependency>());

    [When("{word} is published")]
    public Task WhenIsPublished(string contract) => world.PublishAsync(contract);

    [When("two messages are published")]
    public async Task WhenTwoMessagesArePublished()
    {
        await world.PublishAsync(new A("first"));
        await world.PublishAsync(new A("second"));
    }

    [Then("the consumer of {word} has handled {word} before PublishAsync returns")]
    public void ThenTheConsumerHasHandledBeforePublishAsyncReturns(string consumerContract, string contract)
    {
        world.PublishFailure.ShouldBeNull();
        var published = world.PublishedInstances.ShouldHaveSingleItem();
        world.HandledWhenPublishReturned.ShouldContain(d =>
            d.ConsumerType == world.ConsumerTypeOf(consumerContract) && d.Message.Equals(published));
    }

    [Then("{word} is recorded as published")]
    public void ThenIsRecordedAsPublished(string contract) =>
        world.RecordedAsPublished(contract).ShouldBe(world.PublishedInstances);

    [Then("no consumer runs")]
    public void ThenNoConsumerRuns() => world.Recorder.Deliveries.ShouldBeEmpty();

    [Then("the consumer received an equal message that is not the published instance")]
    public void ThenTheConsumerReceivedACopy()
    {
        var received = world.Recorder.Deliveries.ShouldHaveSingleItem().Message;
        var published = world.PublishedInstances.ShouldHaveSingleItem();
        received.ShouldBe(published);
        received.ShouldNotBeSameAs(published);
    }

    [Then("PublishAsync throws")]
    public void ThenPublishAsyncThrows() => world.PublishFailure.ShouldNotBeNull();

    [Then("each delivery saw a different instance of the scoped dependency")]
    public void ThenEachDeliverySawADifferentScopedDependency()
    {
        var dependencies = world.Recorder.Deliveries.Select(d => d.ScopedDependency).ToList();
        dependencies.Count.ShouldBe(2);
        dependencies.ShouldAllBe(d => d != null);
        dependencies[0].ShouldNotBeSameAs(dependencies[1]);
    }
}
