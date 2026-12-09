using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace PubSub.RabbitMQ.IntegrationTests;

[Collection(RabbitMqCollection.Name)]
public class ConsumerChannelRecoveryTests(RabbitMqFixture rmq)
{
    private const string QueueName = "pubsub.itests.test.stalled.PubSub.RabbitMQ.IntegrationTests.StalledConsumer";

    [Fact]
    public async Task Consumer_keeps_consuming_after_the_broker_closes_its_channel_on_an_acknowledgement_timeout()
    {
        using var http = MgmtHttp();
        var policy = await http.PutAsJsonAsync("/api/policies/%2F/stalled-consumer-timeout", new
        {
            pattern = $"^{QueueName}$",
            definition = new Dictionary<string, object> { ["consumer-timeout"] = 1000 },
            priority = 10,
            apply_to = "queues",
        });
        policy.EnsureSuccessStatusCode();

        using var host = HostBuilder.Build(rmq.ConnectionString, b =>
        {
            b.Publish<StalledMessage>();
            b.Subscribe<StalledMessage, StalledConsumer>();
        });
        await host.StartAsync();

        var publisher = host.Services.GetRequiredService<PubSub.IPublish<StalledMessage>>();
        var recorder = host.Services.GetRequiredService<MessageRecorder>();

        await WaitFor(async () => await ConsumerCount(http) == 1, TimeSpan.FromSeconds(30));
        await publisher.PublishAsync(new StalledMessage(1));
        await WaitFor(async () => await ConsumerCount(http) == 0, TimeSpan.FromSeconds(90));
        recorder.ReleaseStalled.TrySetResult();

        await WaitFor(async () => await ConsumerCount(http) == 1, TimeSpan.FromSeconds(30));
        await publisher.PublishAsync(new StalledMessage(2));
        await WaitFor(() => Task.FromResult(recorder.Stalled.Any(m => m.Id == 2)), TimeSpan.FromSeconds(10));

        await host.StopAsync();
        (await http.DeleteAsync("/api/policies/%2F/stalled-consumer-timeout")).EnsureSuccessStatusCode();
        recorder.Stalled.ShouldContain(m => m.Id == 2);
    }

    [Fact]
    public async Task Consumer_is_recovered_once_when_the_connection_drops()
    {
        const string reconnectedQueue = "pubsub.itests.test.reconnected.PubSub.RabbitMQ.IntegrationTests.ReconnectedConsumer";
        using var http = MgmtHttp();
        using var host = HostBuilder.Build(rmq.ConnectionString, b =>
        {
            b.Publish<ReconnectedMessage>();
            b.Subscribe<ReconnectedMessage, ReconnectedConsumer>();
        });
        await host.StartAsync();

        var publisher = host.Services.GetRequiredService<PubSub.IPublish<ReconnectedMessage>>();
        var recorder = host.Services.GetRequiredService<MessageRecorder>();

        await WaitFor(async () => await ConsumerCount(http, reconnectedQueue) == 1, TimeSpan.FromSeconds(30));
        var connections = await http.GetFromJsonAsync<List<ConnectionInfo>>("/api/connections") ?? [];
        foreach (var connection in connections.Where(c => c.ClientProvidedName == "pubsub-rabbitmq:pubsub-itest"))
        {
            (await http.DeleteAsync($"/api/connections/{Uri.EscapeDataString(connection.Name)}")).EnsureSuccessStatusCode();
        }

        await WaitFor(async () => await ConsumerCount(http, reconnectedQueue) == 0, TimeSpan.FromSeconds(30));
        await WaitFor(async () => await ConsumerCount(http, reconnectedQueue) == 1, TimeSpan.FromSeconds(30));
        await Task.Delay(TimeSpan.FromSeconds(12));
        await publisher.PublishAsync(new ReconnectedMessage(1));
        await WaitFor(() => Task.FromResult(recorder.Reconnected.Any(m => m.Id == 1)), TimeSpan.FromSeconds(10));

        (await ConsumerCount(http, reconnectedQueue)).ShouldBe(1);
        await host.StopAsync();
    }

    private static Task<int> ConsumerCount(HttpClient http) => ConsumerCount(http, QueueName);

    private static async Task<int> ConsumerCount(HttpClient http, string queueName)
    {
        var queue = await http.GetFromJsonAsync<QueueInfo>($"/api/queues/%2F/{queueName}");
        return queue?.Consumers ?? -1;
    }

    private HttpClient MgmtHttp()
    {
        var http = new HttpClient { BaseAddress = new Uri(rmq.ManagementUri) };
        var basic = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{rmq.ManagementUser}:{rmq.ManagementPassword}"));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);
        return http;
    }

    private static async Task WaitFor(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition()) return;
            await Task.Delay(200);
        }
        throw new TimeoutException($"Condition not satisfied within {timeout}");
    }

    private sealed record ConnectionInfo(
        [property: System.Text.Json.Serialization.JsonPropertyName("name")] string Name,
        [property: System.Text.Json.Serialization.JsonPropertyName("client_properties")] ClientProperties? Client)
    {
        public string? ClientProvidedName => Client?.ConnectionName;
    }

    private sealed record ClientProperties([property: System.Text.Json.Serialization.JsonPropertyName("connection_name")] string? ConnectionName);

    private sealed record QueueInfo([property: System.Text.Json.Serialization.JsonPropertyName("consumers")] int Consumers);
}
