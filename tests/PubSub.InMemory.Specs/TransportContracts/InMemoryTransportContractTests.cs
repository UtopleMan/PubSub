using Microsoft.Extensions.DependencyInjection;
using PubSub.TransportContracts;
using Xunit;

namespace PubSub.InMemory.Specs.TransportContracts;

public sealed class InMemoryTransportContractTests : TransportContractTests, IAsyncLifetime
{
    private ServiceProvider? provider;

    protected override Task<IServiceProvider> StartAsync(Action<IPubSubBuilder> register, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddTransportContractFixtures();
        services.AddPubSubInMemory(register);
        provider = services.BuildServiceProvider();
        return Task.FromResult<IServiceProvider>(provider);
    }

    protected override Task SettleAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    protected override Task<IReadOnlyList<TransportDeadLetter>> DeadLettersAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TransportDeadLetter>>(
        [
            .. Transport.DeadLetters.Select(d => new TransportDeadLetter(
                d.Queue,
                d.ConsumerType.FullName ?? d.ConsumerType.Name,
                d.Exception.GetType().FullName ?? d.Exception.GetType().Name)),
        ]);

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (provider is not null)
        {
            await provider.DisposeAsync();
        }
    }

    private InMemoryTransport Transport =>
        (provider ?? throw new InvalidOperationException("The transport has not been started.")).GetRequiredService<InMemoryTransport>();
}
