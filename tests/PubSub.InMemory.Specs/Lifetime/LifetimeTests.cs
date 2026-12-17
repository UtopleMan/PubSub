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

    public void Dispose() => timeout.Dispose();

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

    private sealed class DisposingConsumer(InMemoryTransport transport, IPublish<B> publisher) : ISubscribeTo<A>
    {
        public Task Handle(A message, CancellationToken cancellationToken)
        {
            transport.Dispose();
            return publisher.PublishAsync(new B("after dispose"), CancellationToken.None);
        }
    }
}
