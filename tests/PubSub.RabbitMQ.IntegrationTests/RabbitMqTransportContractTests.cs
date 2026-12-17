using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using PubSub.TransportContracts;
using Xunit;

namespace PubSub.RabbitMQ.IntegrationTests;

[Collection(RabbitMqCollection.Name)]
public sealed class RabbitMqTransportContractTests(RabbitMqFixture rmq) : TransportContractTests, IAsyncLifetime
{
    private const string ERROR_QUEUE_SUFFIX = ".error";
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly HttpClient management = ManagementClient(rmq);
    private IHost? host;
    private IReadOnlyList<string> errorQueues = [];

    protected override async Task<IServiceProvider> StartAsync(Action<IPubSubBuilder> register, CancellationToken cancellationToken)
    {
        PubSubRabbitMqBuilder? registered = null;
        host = HostBuilder.Build(rmq.ConnectionString, b =>
        {
            register(b);
            registered = b;
        }, services => services.AddTransportContractFixtures());
        errorQueues =
        [
            .. registered!.Consumers
                .Where(c => !c.IsBroadcast)
                .Select(c => PubSubTopicResolver.ResolveQueueName(c.Topic, c.ConsumerType) + ERROR_QUEUE_SUFFIX)
                .Distinct(),
        ];
        await host.StartAsync(cancellationToken);
        return host.Services;
    }

    // A queue holds a message until it is acked or nacked, and a failed one is dead-lettered before its nack, so
    // every consumed queue holding nothing twice in a row means every delivery has been settled. The second sample
    // gives a dead letter, published on another channel just before the nack, time to reach its error queue.
    protected override async Task SettleAsync(CancellationToken cancellationToken)
    {
        int idleSamples = 0;
        while (idleSamples < 2)
        {
            await Task.Delay(PollInterval, cancellationToken);
            idleSamples = await ConsumedQueuesAreEmptyAsync(cancellationToken) ? idleSamples + 1 : 0;
        }
    }

    protected override async Task<IReadOnlyList<TransportDeadLetter>> DeadLettersAsync(CancellationToken cancellationToken)
    {
        List<TransportDeadLetter> deadLetters = [];
        foreach (var errorQueue in errorQueues)
        {
            var queue = errorQueue[..^ERROR_QUEUE_SUFFIX.Length];
            foreach (var headers in await PeekHeadersAsync(errorQueue, cancellationToken))
            {
                deadLetters.Add(new TransportDeadLetter(queue, Header(headers, "x-consumer-handler"), Header(headers, "x-exception-type")));
            }
        }
        return deadLetters;
    }

    public Task InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync()
    {
        management.Dispose();
        if (host is not null)
        {
            await host.StopAsync();
            host.Dispose();
        }
    }

    // A queue nobody consumes holds other tests' leftovers, so only consumed queues must be empty.
    private async Task<bool> ConsumedQueuesAreEmptyAsync(CancellationToken cancellationToken)
    {
        var queues = await rmq.ListQueuesAsync(cancellationToken);
        return queues
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split('\t'))
            .Where(columns => int.Parse(columns[2], CultureInfo.InvariantCulture) > 0)
            .All(columns => int.Parse(columns[1], CultureInfo.InvariantCulture) == 0);
    }

    private async Task<IReadOnlyList<JsonElement>> PeekHeadersAsync(string queue, CancellationToken cancellationToken)
    {
        var response = await management.PostAsJsonAsync(
            $"/api/queues/%2F/{Uri.EscapeDataString(queue)}/get",
            new { count = 100, ackmode = "ack_requeue_true", encoding = "auto", truncate = 50000 },
            cancellationToken);
        response.EnsureSuccessStatusCode();
        using var messages = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken)
            ?? throw new InvalidOperationException($"The management API returned nothing for {queue}.");
        return [.. messages.RootElement.EnumerateArray().Select(m => m.GetProperty("properties").GetProperty("headers").Clone())];
    }

    private static string Header(JsonElement headers, string name)
    {
        var value = headers.GetProperty(name);
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Array => Encoding.UTF8.GetString([.. value.EnumerateArray().Select(b => (byte)b.GetInt32())]),
            _ => value.ToString(),
        };
    }

    private static HttpClient ManagementClient(RabbitMqFixture rmq)
    {
        var client = new HttpClient { BaseAddress = new Uri(rmq.ManagementUri) };
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{rmq.ManagementUser}:{rmq.ManagementPassword}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        return client;
    }
}
