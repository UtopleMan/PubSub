namespace PubSub.InMemory.Specs.Infrastructure;

[PubSubTopic("specs.confirm-per-message")]
[ConfirmPerMessage]
public sealed record ConfirmPerMessageA(string Text);

[PubSubTopic("specs.batched")]
[BatchedPublish(10)]
public sealed record BatchedA(string Text);

[PubSubTopic("specs.fire-and-forget")]
[FireAndForget]
public sealed record FireAndForgetA(string Text);

public sealed class RecordingConsumer<T>(Recorder recorder) : ISubscribeTo<T>
    where T : class
{
    public Task Handle(T message, CancellationToken cancellationToken)
    {
        recorder.Record(new Delivery(typeof(RecordingConsumer<T>), message));
        return Task.CompletedTask;
    }
}
