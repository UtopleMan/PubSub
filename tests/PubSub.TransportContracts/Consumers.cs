using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace PubSub.TransportContracts;

public sealed record ContractDelivery(Type ConsumerType, object Message, Guid Scope);

/// <summary>What the contract consumers handled, in the order they handled it.</summary>
public sealed class ContractRecorder
{
    private readonly ConcurrentQueue<ContractDelivery> deliveries = new();

    public IReadOnlyList<ContractDelivery> Deliveries => [.. deliveries];

    public IReadOnlyList<object> MessagesHandledBy<TConsumer>() =>
        [.. deliveries.Where(d => d.ConsumerType == typeof(TConsumer)).Select(d => d.Message)];

    public void Record(ContractDelivery delivery) => deliveries.Enqueue(delivery);
}

/// <summary>A scoped dependency whose identity tells one DI scope from another.</summary>
public sealed class ScopeProbe
{
    public Guid Id { get; } = Guid.NewGuid();
}

public static class TransportContractServices
{
    /// <summary>Registers what the contract consumers depend on; every transport's subclass calls it.</summary>
    public static IServiceCollection AddTransportContractFixtures(this IServiceCollection services)
    {
        services.AddSingleton<ContractRecorder>();
        services.AddScoped<ScopeProbe>();
        return services;
    }
}

public abstract class RecordingConsumer<T>(ContractRecorder recorder, ScopeProbe scope) : ISubscribeTo<T>
    where T : class
{
    public virtual Task Handle(T message, CancellationToken cancellationToken)
    {
        recorder.Record(new ContractDelivery(GetType(), message, scope.Id));
        return Task.CompletedTask;
    }
}

public sealed class DeliveryConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<DeliveryContract>(recorder, scope);

public sealed class FirstCopyConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<CopyPerConsumerContract>(recorder, scope);

public sealed class SecondCopyConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<CopyPerConsumerContract>(recorder, scope);

public sealed class FirstCompetingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<CompetingContract>(recorder, scope);

public sealed class SecondCompetingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<CompetingContract>(recorder, scope);

public sealed class FirstBroadcastConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<BroadcastContract>(recorder, scope);

public sealed class SecondBroadcastConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<BroadcastContract>(recorder, scope);

public sealed class RoutedConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<RoutedContract>(recorder, scope);

public sealed class ScopeConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<ScopeContract>(recorder, scope);

public sealed class FailingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<DeadLetterContract>(recorder, scope)
{
    public override async Task Handle(DeadLetterContract message, CancellationToken cancellationToken)
    {
        await base.Handle(message, cancellationToken);
        throw new InvalidOperationException($"The consumer of {message.Text} failed.");
    }
}

public sealed class FailingBroadcastConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<BroadcastDropContract>(recorder, scope)
{
    public override async Task Handle(BroadcastDropContract message, CancellationToken cancellationToken)
    {
        await base.Handle(message, cancellationToken);
        throw new InvalidOperationException($"The broadcast consumer of {message.Text} failed.");
    }
}

public sealed class StarConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<StarContract>(recorder, scope);

public sealed class HashConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<HashContract>(recorder, scope);

public sealed class InnerHashConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<InnerHashContract>(recorder, scope);

public sealed class LiteralWildcardConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<LiteralWildcardContract>(recorder, scope);

public sealed class ExactBindingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<ExactBindingContract>(recorder, scope);

public sealed class StarBindingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<StarBindingContract>(recorder, scope);

public sealed class HashBindingConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<HashBindingContract>(recorder, scope);

public sealed class EmptyKeyConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<EmptyKeyContract>(recorder, scope);

public sealed class OneWordConsumer(ContractRecorder recorder, ScopeProbe scope)
    : RecordingConsumer<OneWordContract>(recorder, scope);
