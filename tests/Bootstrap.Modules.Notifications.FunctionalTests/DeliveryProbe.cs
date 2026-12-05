using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

/// <summary>
/// A handler the tests add after the module's own, so it runs once NotifyAssignee has sent its mail and saved
/// its inbox row. The tests wait on it instead of polling: <see cref="DeliveredAsync"/> completes on the nth
/// delivery of an item's event.
/// </summary>
public sealed class DeliveryProbe : IIntegrationEventHandler<TodoItemAssigned>, IIntegrationEventHandler<TodoItemCompleted>
{
    private readonly Lock _gate = new();
    private readonly List<(Guid ItemId, Type Event)> _deliveries = [];
    private readonly List<(Guid ItemId, Type Event, int Count, TaskCompletionSource Done)> _waiters = [];

    public Task HandleAsync(TodoItemAssigned integrationEvent, CancellationToken cancellationToken) => Record(integrationEvent.ItemId, typeof(TodoItemAssigned));

    public Task HandleAsync(TodoItemCompleted integrationEvent, CancellationToken cancellationToken) => Record(integrationEvent.ItemId, typeof(TodoItemCompleted));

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
