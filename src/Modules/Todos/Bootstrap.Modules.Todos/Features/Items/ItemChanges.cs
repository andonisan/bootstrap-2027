using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.Modules.Todos.Features.Items;

/// <summary>What every change to an item does: load its list, change the item through the list, save, and answer the item.</summary>
internal static class ItemChanges
{
    public static async Task<Result<ItemView>> ChangeItemAsync(
        this TodosDbContext db, ListId listId, Func<TodoList, Result<Item>> change, TimeProvider clock, CancellationToken cancellationToken) =>
        (await (await db.FindListAsync(listId, cancellationToken)).OrError(TodosErrors.ItemNotFound).Then(change)
            .ThenAsync(item => db.SaveAsync(item, TodosErrors.ListChanged, cancellationToken)))
            .Then<Item, ItemView>(item => ItemView.From(item, clock));
}
