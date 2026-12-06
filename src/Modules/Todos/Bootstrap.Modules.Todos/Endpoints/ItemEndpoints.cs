using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bootstrap.Modules.Todos.Endpoints;

internal static class ItemEndpoints
{
    public static async Task<Results<Created<ItemView>, ProblemHttpResult>> AddItemAsync(
        ListId listId, AddItemRequest request, [AsParameters] TodosServices services, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity("todos.item.add", listId.Value);
        var added = await (await ListEndpoints.FindAsync(services.Db, listId, ct)).OrError(TodosErrors.ListNotFound)
            .Then(list => ItemDraft.Create(request.Title, request.DueDate, request.Assignee).Then(draft => list.AddItem(draft, CreatedAt.Now(services.Clock))))
            .ThenAsync(item =>
            {
                TodosTelemetry.Tag(activity, listId.Value, item.Id.Value);
                return services.Db.SaveAsync(item, TodosErrors.ListChanged, ct);
            });
        if (added is Item)
            services.Telemetry.ItemAdded();
        return added.ToHttp(item => TypedResults.Created($"/api/lists/{listId}/items/{item.Id}", ItemView.From(item, services.Clock)));
    }

    public static Task<Results<Ok<ItemView>, ProblemHttpResult>> CompleteItemAsync(
        ListId listId, ItemId itemId, [AsParameters] TodosServices services, CancellationToken ct) =>
        ChangeAsync(new ItemRef(listId, itemId, "todos.item.complete"), services, list => list.CompleteItem(itemId, CompletedAt.Now(services.Clock)), ct);

    public static Task<Results<Ok<ItemView>, ProblemHttpResult>> ReopenItemAsync(
        ListId listId, ItemId itemId, [AsParameters] TodosServices services, CancellationToken ct) =>
        ChangeAsync(new ItemRef(listId, itemId, "todos.item.reopen"), services, list => list.ReopenItem(itemId), ct);

    public static Task<Results<Ok<ItemView>, ProblemHttpResult>> AssignItemAsync(
        ListId listId, ItemId itemId, AssignItemRequest request, [AsParameters] TodosServices services, CancellationToken ct) =>
        ChangeAsync(new ItemRef(listId, itemId, "todos.item.assign"), services,
            list => AssigneeChoice.Create(request.Assignee).Then(choice => list.AssignItem(itemId, choice, OccurredAt.Now(services.Clock))), ct);

    public static Task<Results<Ok<ItemView>, ProblemHttpResult>> SetItemDueDateAsync(
        ListId listId, ItemId itemId, SetDueDateRequest request, [AsParameters] TodosServices services, CancellationToken ct) =>
        ChangeAsync(new ItemRef(listId, itemId, "todos.item.set_due_date"), services, list => list.SetItemDueDate(itemId, DueDate.From(request.DueDate)), ct);

    private static async Task<Results<Ok<ItemView>, ProblemHttpResult>> ChangeAsync(
        ItemRef target, TodosServices services, Func<TodoList, Result<Item>> change, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity(target.Operation, target.ListId.Value, target.ItemId.Value);
        var list = await ListEndpoints.FindAsync(services.Db, target.ListId, ct);
        var wasDone = list?.FindItem(target.ItemId)?.State == ItemState.Done;
        var changed = await list.OrError(TodosErrors.ItemNotFound).Then(change)
            .ThenAsync(item => services.Db.SaveAsync(item, TodosErrors.ListChanged, ct));

        // Counted after the save, and only on a real transition: completing a done item counts nothing.
        if (changed is Item item)
            CountTransition(services.Telemetry, item, wasDone);

        return changed.ToHttp(item => TypedResults.Ok(ItemView.From(item, services.Clock)));
    }

    private static void CountTransition(TodosTelemetry telemetry, Item item, bool wasDone)
    {
        if (!wasDone && item.CompletedAt is { } completedAt)
            telemetry.ItemCompleted(item.ListId.Value, item.Id.Value, item.CreatedAt.Until(completedAt));
        else if (wasDone && item.State == ItemState.Open)
            telemetry.ItemReopened(item.ListId.Value, item.Id.Value);
    }

    private readonly record struct ItemRef(ListId ListId, ItemId ItemId, string Operation);
}
