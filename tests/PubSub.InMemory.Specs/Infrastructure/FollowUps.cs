using Microsoft.Extensions.DependencyInjection;

namespace PubSub.InMemory.Specs.Infrastructure;

public sealed class FollowUps
{
    private readonly Dictionary<Type, IReadOnlyList<string>> byContract = [];
    private readonly Dictionary<Type, Exception> failures = [];

    public void Add(Type contract, IReadOnlyList<string> contracts) => byContract[contract] = contracts;

    public void FailWith(Type contract, Exception failure) => failures[contract] = failure;

    public async Task PublishAfterAsync(Type contract, IServiceProvider services, CancellationToken cancellationToken)
    {
        foreach (var followUp in byContract.GetValueOrDefault(contract, []))
        {
            await PublishAsync(services, followUp, cancellationToken);
        }
        if (failures.TryGetValue(contract, out var failure))
        {
            throw failure;
        }
    }

    private static Task PublishAsync(IServiceProvider services, string contract, CancellationToken cancellationToken) =>
        contract switch
        {
            "B" => Publish(services, new B(contract), cancellationToken),
            "B1" => Publish(services, new B1(contract), cancellationToken),
            "B2" => Publish(services, new B2(contract), cancellationToken),
            "C" => Publish(services, new C(contract), cancellationToken),
            "D" => Publish(services, new D(contract), cancellationToken),
            _ => throw new ArgumentException($"No follow-up contract {contract}.", nameof(contract)),
        };

    private static Task Publish<T>(IServiceProvider services, T message, CancellationToken cancellationToken)
        where T : class =>
        services.GetRequiredService<IPublish<T>>().PublishAsync(message, cancellationToken);
}
