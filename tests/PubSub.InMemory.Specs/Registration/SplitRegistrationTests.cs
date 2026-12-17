using Microsoft.Extensions.DependencyInjection;
using PubSub.InMemory.Specs.Infrastructure;
using Shouldly;
using Xunit;

namespace PubSub.InMemory.Specs.Registration;

public sealed class SplitRegistrationTests : IDisposable
{
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task Consumers_registered_by_two_AddPubSubInMemory_calls_both_receive_their_contracts()
    {
        var recorder = new Recorder();
        var services = new ServiceCollection()
            .AddSingleton(recorder)
            .AddSingleton(new FollowUps())
            .AddPubSubInMemory(b => b.Publish<A>().Subscribe<A, ConsumerOf<A>>())
            .AddPubSubInMemory(b => b.Publish<B>().Subscribe<B, ConsumerOf<B>>());
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("first"), timeout.Token);
        await provider.GetRequiredService<IPublish<B>>().PublishAsync(new B("second"), timeout.Token);

        recorder.Deliveries.Select(d => d.ConsumerType).ShouldBe([typeof(ConsumerOf<A>), typeof(ConsumerOf<B>)]);
    }

    public void Dispose() => timeout.Dispose();
}
