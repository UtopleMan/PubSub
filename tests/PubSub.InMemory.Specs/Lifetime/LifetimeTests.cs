using Microsoft.Extensions.DependencyInjection;
using PubSub.InMemory.Specs.Infrastructure;
using Shouldly;
using Xunit;

namespace PubSub.InMemory.Specs.Lifetime;

public sealed class LifetimeTests : IDisposable
{
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));

    [Fact]
    public async Task Consumer_token_is_cancelled_when_the_transport_is_disposed()
    {
        var provider = BuildProvider();
        await provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("hello"), timeout.Token);
        var consumerToken = provider.GetRequiredService<TokenRecorder>().Tokens.ShouldHaveSingleItem();
        consumerToken.IsCancellationRequested.ShouldBeFalse();

        await provider.DisposeAsync();

        consumerToken.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task Consumer_token_is_not_the_publishers_token()
    {
        await using var provider = BuildProvider();
        using var publisherCancellation = new CancellationTokenSource();
        await provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("hello"), publisherCancellation.Token);
        var consumerToken = provider.GetRequiredService<TokenRecorder>().Tokens.ShouldHaveSingleItem();

        await publisherCancellation.CancelAsync();

        consumerToken.CanBeCanceled.ShouldBeTrue();
        consumerToken.IsCancellationRequested.ShouldBeFalse();
    }

    [Fact]
    public async Task Disposing_the_transport_twice_does_not_throw()
    {
        await using var provider = BuildProvider();
        var transport = provider.GetRequiredService<InMemoryTransport>();

        transport.Dispose();

        Should.NotThrow(transport.Dispose);
    }

    [Fact]
    public async Task A_publish_after_dispose_throws_ObjectDisposedException_and_records_nothing()
    {
        await using var provider = BuildProvider();
        var transport = provider.GetRequiredService<InMemoryTransport>();
        transport.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(
            () => provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("hello"), timeout.Token));

        transport.Published<A>().ShouldBeEmpty();
        provider.GetRequiredService<TokenRecorder>().Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_cascade_running_when_the_transport_is_disposed_completes_with_a_cancelled_token()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TokenRecorder>();
        services.AddPubSubInMemory(b => b
            .Publish<A>()
            .Publish<B>()
            .Subscribe<A, DisposingConsumer>()
            .Subscribe<B, TokenRecordingConsumerOfB>());
        await using var provider = services.BuildServiceProvider();

        await Should.NotThrowAsync(
            () => provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("hello"), timeout.Token));

        provider.GetRequiredService<TokenRecorder>().Tokens.ShouldHaveSingleItem().IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public async Task An_outer_publish_waiting_for_a_running_cascade_throws_ObjectDisposedException_once_disposed()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TokenRecorder>();
        services.AddSingleton<Hold>();
        services.AddPubSubInMemory(b => b
            .Publish<A>()
            .Publish<B>()
            .Subscribe<A, HoldingConsumer>()
            .Subscribe<B, TokenRecordingConsumerOfB>());
        await using var provider = services.BuildServiceProvider();
        var hold = provider.GetRequiredService<Hold>();
        var first = provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("first"), timeout.Token);
        await hold.Entered.Task.WaitAsync(timeout.Token);
        var waiting = Task.Run(
            () => provider.GetRequiredService<IPublish<B>>().PublishAsync(new B("waiting"), timeout.Token), timeout.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(100), timeout.Token);

        provider.GetRequiredService<InMemoryTransport>().Dispose();
        hold.Release.SetResult();

        await first.WaitAsync(timeout.Token);
        await Should.ThrowAsync<ObjectDisposedException>(() => waiting.WaitAsync(timeout.Token));
        provider.GetRequiredService<TokenRecorder>().Tokens.ShouldBeEmpty();
    }

    [Fact]
    public async Task Disposing_while_an_outer_publish_ends_never_throws()
    {
        for (int attempt = 0; attempt < 2000; attempt++)
        {
            await using var provider = BuildProvider();
            var transport = provider.GetRequiredService<InMemoryTransport>();
            var publisher = provider.GetRequiredService<IPublish<A>>();
            var publish = Task.Run(() => PublishIgnoringDisposedAsync(publisher), timeout.Token);
            var dispose = Task.Run(transport.Dispose, timeout.Token);

            await Should.NotThrowAsync(() => Task.WhenAll(publish, dispose));
        }
    }

    public void Dispose() => timeout.Dispose();

    private async Task PublishIgnoringDisposedAsync(IPublish<A> publisher)
    {
        try
        {
            await publisher.PublishAsync(new A("racing"), timeout.Token);
        }
        catch (ObjectDisposedException)
        {
            // A publish that loses the race to Dispose is expected to throw; only Dispose throwing fails the test.
        }
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<TokenRecorder>();
        services.AddPubSubInMemory(b => b.Publish<A>().Subscribe<A, TokenRecordingConsumer>());
        return services.BuildServiceProvider();
    }

    private sealed class TokenRecorder
    {
        public List<CancellationToken> Tokens { get; } = [];
    }

    private sealed class TokenRecordingConsumer(TokenRecorder recorder) : ISubscribeTo<A>
    {
        public Task Handle(A message, CancellationToken cancellationToken)
        {
            recorder.Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }
    }

    private sealed class TokenRecordingConsumerOfB(TokenRecorder recorder) : ISubscribeTo<B>
    {
        public Task Handle(B message, CancellationToken cancellationToken)
        {
            recorder.Tokens.Add(cancellationToken);
            return Task.CompletedTask;
        }
    }

    private sealed class Hold
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class HoldingConsumer(Hold hold) : ISubscribeTo<A>
    {
        public async Task Handle(A message, CancellationToken cancellationToken)
        {
            hold.Entered.SetResult();
            await hold.Release.Task;
        }
    }

    private sealed class DisposingConsumer(InMemoryTransport transport, IPublish<B> publisher) : ISubscribeTo<A>
    {
        public Task Handle(A message, CancellationToken cancellationToken)
        {
            transport.Dispose();
            return publisher.PublishAsync(new B("after dispose"), CancellationToken.None);
        }
    }
}
