using Microsoft.Extensions.DependencyInjection;
using PubSub.InMemory.Specs.Infrastructure;
using Shouldly;
using Xunit;

namespace PubSub.InMemory.Specs.RunToCompletion;

public sealed class RunToCompletionTests : IDisposable
{
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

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

        var first = provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("first"), timeout.Token);
        await latch.Entered.Task.WaitAsync(timeout.Token);
        var second = Task.Run(
            () => provider.GetRequiredService<IPublish<C>>().PublishAsync(new C("second"), timeout.Token));
        await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);

        second.IsCompleted.ShouldBeFalse();
        latch.Release.SetResult();
        await Task.WhenAll(first, second).WaitAsync(timeout.Token);
        recorder.Deliveries.Select(d => d.Message.GetType().Name).ShouldBe(["A", "B", "C"]);
    }

    [Fact]
    public async Task A_publish_from_background_work_a_consumer_started_is_delivered_after_the_cascade_finished()
    {
        var recorder = new Recorder();
        var latch = new Latch();
        var background = new BackgroundWork();
        var services = new ServiceCollection()
            .AddSingleton(recorder)
            .AddSingleton(new FollowUps())
            .AddSingleton(latch)
            .AddSingleton(background)
            .AddPubSubInMemory(b => b
                .Publish<A>()
                .Publish<B>()
                .Subscribe<A, ConsumerOfAThatPublishesInTheBackground>()
                .Subscribe<B, ConsumerOf<B>>());
        await using var provider = services.BuildServiceProvider();

        await provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("first"), timeout.Token);
        latch.Release.SetResult();
        await background.Publish.WaitAsync(timeout.Token);

        recorder.Deliveries.ShouldHaveSingleItem().Message.ShouldBe(new B("background"));
    }

    public void Dispose() => timeout.Dispose();

    public sealed class Latch
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public sealed class BackgroundWork
    {
        public Task Publish { get; set; } = Task.CompletedTask;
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

    public sealed class ConsumerOfAThatPublishesInTheBackground(Latch latch, BackgroundWork background, IPublish<B> publisher)
        : ISubscribeTo<A>
    {
        public Task Handle(A message, CancellationToken cancellationToken)
        {
            background.Publish = Task.Run(async () =>
            {
                await latch.Release.Task.WaitAsync(cancellationToken);
                await publisher.PublishAsync(new B("background"), cancellationToken);
            }, cancellationToken);
            return Task.CompletedTask;
        }
    }
}
