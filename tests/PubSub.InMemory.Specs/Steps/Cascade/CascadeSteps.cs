using PubSub.InMemory.Specs.Infrastructure;
using Reqnroll;
using Shouldly;

namespace PubSub.InMemory.Specs.Steps.Cascade;

[Binding]
public sealed class CascadeSteps(CascadeWorld cascade, TransportWorld world)
{
    private const string CONTRACT_LIST = @"(\w+(?:, \w+)*)";

    [Given($@"^a consumer of (\w+) that publishes {CONTRACT_LIST}$")]
    public void GivenAConsumerThatPublishes(string contract, string contracts) =>
        cascade.SubscribeConsumerOf(contract, Split(contracts));

    [Then($"^the messages are handled in the order {CONTRACT_LIST}$")]
    public void ThenTheMessagesAreHandledInTheOrder(string contracts)
    {
        world.PublishFailure.ShouldBeNull();
        world.Recorder.Deliveries.Select(d => d.Message.GetType().Name).ShouldBe(Split(contracts));
    }

    private static string[] Split(string contracts) =>
        contracts.Split(", ", StringSplitOptions.TrimEntries);
}
