using Testcontainers.RabbitMq;
using Xunit;

namespace PubSub.RabbitMQ.IntegrationTests;

public sealed class RabbitMqFixture : IAsyncLifetime
{
    private RabbitMqContainer? _container;

    public string ConnectionString { get; private set; } = string.Empty;
    public string ManagementUri { get; private set; } = string.Empty;
    public string ManagementUser { get; private set; } = string.Empty;
    public string ManagementPassword { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        _container = new RabbitMqBuilder()
            .WithImage("rabbitmq:3.13-management")
            .WithUsername("admin")
            .WithPassword("admin")
            .WithPortBinding(15672, assignRandomHostPort: true)
            .Build();
        await _container.StartAsync();
        ConnectionString = _container.GetConnectionString();
        ManagementUri = $"http://{_container.Hostname}:{_container.GetMappedPublicPort(15672)}";
        ManagementUser = "admin";
        ManagementPassword = "admin";
    }

    /// <summary>
    /// Each queue's name, messages (ready plus unacked) and consumers, tab-separated, one queue per line. Read from
    /// the queues themselves, so unlike the management API's statistics it is never stale, and it sees exclusive queues.
    /// </summary>
    public async Task<string> ListQueuesAsync(CancellationToken cancellationToken)
    {
        var container = _container ?? throw new InvalidOperationException("The broker has not been started.");
        var result = await container.ExecAsync(
            ["rabbitmqctl", "list_queues", "--quiet", "--no-table-headers", "name", "messages", "consumers"], cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"rabbitmqctl list_queues failed: {result.Stderr}");
        }
        return result.Stdout;
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class RabbitMqCollection : ICollectionFixture<RabbitMqFixture>
{
    public const string Name = "rabbitmq";
}
