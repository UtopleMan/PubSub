using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace PubSub.RabbitMQ.IntegrationTests;

[Collection(RabbitMqCollection.Name)]
public class BroadcastSubscriptionTests(RabbitMqFixture rmq)
{
    [Fact]
    public async Task Two_broadcast_subscribers_in_separate_hosts_both_receive_one_published_message()
    {
        using var first = BroadcastHost();
        using var second = BroadcastHost();
        await first.StartAsync();
        await second.StartAsync();

        await first.Services.GetRequiredService<PubSub.IPublish<BroadcastMessage>>().PublishAsync(new BroadcastMessage("b-1"));

        var firstRecorder = first.Services.GetRequiredService<MessageRecorder>();
        var secondRecorder = second.Services.GetRequiredService<MessageRecorder>();
        await WaitFor(() => !firstRecorder.Broadcast.IsEmpty && !secondRecorder.Broadcast.IsEmpty, TimeSpan.FromSeconds(10));
        firstRecorder.Broadcast.Select(m => m.Marker).ShouldBe(["b-1"]);
        secondRecorder.Broadcast.Select(m => m.Marker).ShouldBe(["b-1"]);

        await first.StopAsync();
        await second.StopAsync();
    }

    [Fact]
    public async Task A_broadcast_subscribers_queue_is_gone_after_its_host_stops()
    {
        using var host = BroadcastHost();
        await host.StartAsync();
        var queue = host.Services.GetServices<IHostedService>()
            .OfType<RabbitMqConsumerHost<BroadcastMessage, BroadcastConsumer>>()
            .Single()
            .QueueName;
        (await QueueExistsAsync(queue)).ShouldBeTrue();

        await host.StopAsync();

        await WaitForAsync(async () => !await QueueExistsAsync(queue), TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_broadcast_subscribers_queue_is_named_by_the_broker()
    {
        using var host = BroadcastHost();
        await host.StartAsync();

        var queue = host.Services.GetServices<IHostedService>()
            .OfType<RabbitMqConsumerHost<BroadcastMessage, BroadcastConsumer>>()
            .Single()
            .QueueName;
        queue.ShouldStartWith("amq.gen-");

        await host.StopAsync();
    }

    private IHost BroadcastHost() =>
        HostBuilder.Build(rmq.ConnectionString, b =>
        {
            b.Publish<BroadcastMessage>();
            b.SubscribeBroadcast<BroadcastMessage, BroadcastConsumer>();
        });

    // A passive declare from another connection cannot tell: an exclusive queue answers it with RESOURCE_LOCKED.
    private async Task<bool> QueueExistsAsync(string queue)
    {
        using var http = new HttpClient { BaseAddress = new Uri(rmq.ManagementUri) };
        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{rmq.ManagementUser}:{rmq.ManagementPassword}"));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", basic);
        var response = await http.GetAsync($"/api/queues/%2F/{queue}");
        return response.StatusCode switch
        {
            HttpStatusCode.OK => true,
            HttpStatusCode.NotFound => false,
            _ => throw new InvalidOperationException($"Management API answered {response.StatusCode} for queue {queue}"),
        };
    }

    private static async Task WaitFor(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition()) return;
            await Task.Delay(50);
        }
        throw new TimeoutException($"Condition not satisfied within {timeout}");
    }

    private static async Task WaitForAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (await condition()) return;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Condition not satisfied within {timeout}");
    }
}
