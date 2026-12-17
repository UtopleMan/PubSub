using PubSub.InMemory.Specs.Infrastructure;
using Reqnroll;
using Shouldly;

namespace PubSub.InMemory.Specs.Steps.Registration;

[Binding]
public sealed class RegistrationSteps(PublishModeWorld modes, TransportRegistrationWorld registration)
{
    [Given("a {word} contract {word} and a consumer of {word}")]
    public void GivenAModeContractAndAConsumer(string mode, string contract, string consumerContract) =>
        modes.SubscribeModeContract(mode, contract);

    [When("{word} is published through {word}")]
    public Task WhenIsPublishedThrough(string contract, string publisherInterface) =>
        modes.PublishThroughAsync(contract, publisherInterface);

    [When("the {word} transport and then the {word} transport are added to one service collection")]
    public void WhenTwoTransportsAreAdded(string first, string second) => registration.AddTransports(first, second);

    [Then("registration throws")]
    public void ThenRegistrationThrows() => registration.RegistrationFailure.ShouldNotBeNull();

    [Then("resolving {word} fails")]
    public void ThenResolvingFails(string publisherInterface) =>
        Should.Throw<InvalidOperationException>(() => modes.ResolvePublisher(publisherInterface));
}
