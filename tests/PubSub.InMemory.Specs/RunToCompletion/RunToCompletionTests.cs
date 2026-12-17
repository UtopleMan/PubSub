using Microsoft.Extensions.DependencyInjection;
using PubSub.InMemory.Specs.Infrastructure;
using Shouldly;
using Xunit;

namespace PubSub.InMemory.Specs.RunToCompletion;

public sealed class RunToCompletionTests
{
    [Fact]
    public async Task A_second_outer_publish_from_another_thread_completes_after_the_first_cascade_is_handled()
    {
        var recorder = new Recorder();
        var followUps = new FollowUps();
        followUps.Add(typeof(A), ["B"]);
        var latch = new Latch();
        var services = new ServiceCollection()
            .AddSingleton(recorder)
            .AddSingleton(followUps)
            .AddSingleton(latch)
            .AddPubSubInMemory(b => b
                .Publish<A>()
                .Publish<B>()
                .Publish<C>()
                .Subscribe<A, ConsumerOfAThatWaits>()
                .Subscribe<B, ConsumerOf<B>>()
                .Subscribe<C, ConsumerOf<C>>());
        await using var provider = services.BuildServiceProvider();

        var first = provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("first"));
        await latch.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = Task.Run(
            () => provider.GetRequiredService<IPublish<C>>().PublishAsync(new C("second")));
        await Task.Delay(TimeSpan.FromMilliseconds(100));

        second.IsCompleted.ShouldBeFalse();
        latch.Release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        recorder.Deliveries.Select(d => d.Message.GetType().Name).ShouldBe(["A", "B", "C"]);
    }

    public sealed class Latch
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed class ConsumerOfAThatWaits(Latch latch, Recorder recorder, FollowUps followUps, IServiceProvider services)
        : ISubscribeTo<A>
    {
        public async Task Handle(A message, CancellationToken cancellationToken)
        {
            latch.Entered.SetResult();
            await latch.Release.Task.WaitAsync(cancellationToken);
            await new ConsumerOf<A>(recorder, followUps, services).Handle(message, cancellationToken);
        }
    }
}
