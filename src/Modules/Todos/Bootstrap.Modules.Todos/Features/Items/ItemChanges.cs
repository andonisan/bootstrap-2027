using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items;

/// <summary>What every change to an item does: load its list, change it through the list, save, and count the transition.</summary>
internal sealed class ItemChanges(TodosDbContext db, TimeProvider clock, TodosTelemetry telemetry)
{
    public async Task<Result<ItemView>> ApplyAsync(string operation, ListId listId, ItemId itemId, Func<TodoList, Result<Item>> change, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity(operation, listId.Value, itemId.Value);
        var list = await db.FindListAsync(listId, ct);
        var wasDone = list?.FindItem(itemId)?.State == ItemState.Done;
        var changed = await list.OrError(TodosErrors.ItemNotFound).Then(change)
            .ThenAsync(item => db.SaveAsync(item, TodosErrors.ListChanged, ct));

        // Counted after the save, and only on a real transition: completing a done item counts nothing.
        if (changed is Item item)
            CountTransition(item, wasDone);

        return changed.Then<Item, ItemView>(saved => ItemView.From(saved, clock));
    }

    private void CountTransition(Item item, bool wasDone)
    {
        if (!wasDone && item.CompletedAt is { } completedAt)
            telemetry.ItemCompleted(item.ListId.Value, item.Id.Value, item.CreatedAt.Until(completedAt));
        else if (wasDone && item.State == ItemState.Open)
            telemetry.ItemReopened(item.ListId.Value, item.Id.Value);
    }
}
