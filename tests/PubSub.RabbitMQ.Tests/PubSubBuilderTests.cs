using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace PubSub.RabbitMQ.Tests;

public class PubSubBuilderTests
{
    [Fact]
    public void AddPubSubRabbitMq_RegistersWhatAnIPubSubBuilderExtensionDeclares()
    {
        PubSubRabbitMqBuilder? rabbit = null;

        new ServiceCollection().AddPubSubRabbitMq(new PubSubRabbitMqOptions(), builder =>
        {
            rabbit = builder;
            builder.AddOrders();
        });

        rabbit!.Publishers.ShouldHaveSingleItem().MessageType.ShouldBe(typeof(OrderPlaced));
        var subscribed = rabbit.Consumers[0];
        (subscribed.ConsumerType, subscribed.Topic.Queue, subscribed.Concurrency, subscribed.Prefetch, subscribed.IsBroadcast)
            .ShouldBe((typeof(OrderRecorder), "orders.recorder", (ushort)2, (ushort)4, false));
        var broadcast = rabbit.Consumers[1];
        (broadcast.ConsumerType, broadcast.IsBroadcast).ShouldBe((typeof(OrderBroadcastRecorder), true));
        rabbit.Consumers.Count.ShouldBe(2);
    }

    [Fact]
    public void IPubSubBuilder_ReturnsTheSameBuilder_ForChaining()
    {
        IPubSubBuilder? captured = null;
        IPubSubBuilder? chained = null;

        new ServiceCollection().AddPubSubRabbitMq(new PubSubRabbitMqOptions(), builder =>
        {
            captured = builder;
            chained = builder.AddOrders();
        });

        chained.ShouldBeSameAs(captured);
    }
}

[PubSubTopic("orders.placed", Exchange = "orders")]
public sealed record OrderPlaced(string Id);

public sealed class OrderRecorder : ISubscribeTo<OrderPlaced>
{
    public Task Handle(OrderPlaced message, CancellationToken cancellationToken) => Task.CompletedTask;
}

public sealed class OrderBroadcastRecorder : ISubscribeTo<OrderPlaced>
{
    public Task Handle(OrderPlaced message, CancellationToken cancellationToken) => Task.CompletedTask;
}

internal static class OrderRegistrations
{
    public static IPubSubBuilder AddOrders(this IPubSubBuilder builder) => builder
        .Publish<OrderPlaced>()
        .Subscribe<OrderPlaced, OrderRecorder>(queueName: "orders.recorder", concurrencyOverride: 2, prefetchOverride: 4)
        .SubscribeBroadcast<OrderPlaced, OrderBroadcastRecorder>();
}
