using System.Text;
using PubSub.InMemory.Specs.Infrastructure;
using Reqnroll;
using Shouldly;

namespace PubSub.InMemory.Specs.Steps.DeadLetters;

[Binding]
public sealed class DeadLetterSteps(DeadLetterWorld deadLetters, TransportWorld world)
{
    [Given("a consumer of {word} that throws")]
    public void GivenAConsumerThatThrows(string contract) => deadLetters.SubscribeFailingConsumerOf(contract, []);

    [Given(@"^a consumer of (\w+) that publishes (\w+) then throws$")]
    public void GivenAConsumerThatPublishesThenThrows(string contract, string publishes) =>
        deadLetters.SubscribeFailingConsumerOf(contract, [publishes]);

    [When("a body of {word} that can't be deserialized is published")]
    public Task WhenABodyThatCantBeDeserializedIsPublished(string contract) =>
        deadLetters.PublishUndeserializableAsync(contract);

    [Then("{word} is a dead letter with the consumer's type, queue and exception")]
    public void ThenIsADeadLetter(string contract)
    {
        var deadLetter = world.DeadLetters.ShouldHaveSingleItem();
        deadLetter.ConsumerType.ShouldBe(world.ConsumerTypeOf(contract));
        deadLetter.Queue.ShouldBe(deadLetters.QueueOf(contract));
        if (deadLetters.PublishedUndeserializableBody)
        {
            Encoding.UTF8.GetString(deadLetter.Message.ShouldBeOfType<byte[]>())
                .ShouldContain($"\"{UndeserializableText.Value}\"");
            deadLetter.Exception.ShouldBeOfType<UndeserializableTextException>();
        }
        else
        {
            deadLetter.Message.ShouldBe(world.PublishedInstances.ShouldHaveSingleItem());
            deadLetter.Exception.ShouldBeSameAs(deadLetters.ConsumerFailure);
        }
    }
}
