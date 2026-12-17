using Microsoft.Extensions.DependencyInjection;
using PubSub.InMemory.Specs.Infrastructure;
using Shouldly;
using Xunit;

namespace PubSub.InMemory.Specs.Lifetime;

public sealed class LifetimeTests
{
    [Fact]
    public async Task Consumer_token_is_cancelled_when_the_transport_is_disposed()
    {
        var provider = BuildProvider();
        await provider.GetRequiredService<IPublish<A>>().PublishAsync(new A("hello"));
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
}
