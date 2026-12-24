using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

public sealed class DeliveryProbe : IIntegrationEventHandler<Assignment>, IIntegrationEventHandler<Completion>, IIntegrationEventHandler<Nudge>
{
    private readonly Lock _gate = new();
    private readonly List<(Guid ItemId, Type Event)> _deliveries = [];
    private readonly List<(Guid ItemId, Type Event, int Count, TaskCompletionSource Done)> _waiters = [];

    public Task HandleAsync(Assignment integrationEvent, CancellationToken cancellationToken) => Record(integrationEvent.ItemId, typeof(Assignment));

    public Task HandleAsync(Completion integrationEvent, CancellationToken cancellationToken) => Record(integrationEvent.ItemId, typeof(Completion));

    public Task HandleAsync(Nudge integrationEvent, CancellationToken cancellationToken) => Record(integrationEvent.ItemId, typeof(Nudge));

    public Task DeliveredAsync<TEvent>(Guid itemId, int count, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _waiters.Add((itemId, typeof(TEvent), count, done));
            Release();
        }
        return done.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
    }

    private Task Record(Guid itemId, Type type)
    {
        lock (_gate)
        {
            _deliveries.Add((itemId, type));
            Release();
        }
        return Task.CompletedTask;
    }

    private void Release()
    {
        foreach (var waiter in _waiters.Where(w => _deliveries.Count(d => d.ItemId == w.ItemId && d.Event == w.Event) >= w.Count).ToArray())
        {
            waiter.Done.TrySetResult();
            _waiters.Remove(waiter);
        }
    }
}
