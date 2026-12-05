using Bootstrap.BuildingBlocks.Http;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Endpoints;

internal static class TodoEndpoints
{
    public static void MapTodoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var lists = endpoints.MapGroup("/api/lists").WithTags("Todos");

        lists.MapGet("/", GetListsAsync);
        lists.MapPost("/", CreateListAsync).AddEndpointFilter<ValidationFilter<CreateListRequest>>();
        lists.MapGet("/{listId:guid}", GetListAsync);
        lists.MapPost("/{listId:guid}/items", AddItemAsync).AddEndpointFilter<ValidationFilter<AddItemRequest>>();

        var item = lists.MapGroup("/{listId:guid}/items/{itemId:guid}");
        item.MapPost("/complete", (Guid listId, Guid itemId, [AsParameters] TodoServices services, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId, "todos.item.complete"), services, todo => todo.Complete(services.Clock.GetUtcNow()), ct));
        item.MapPost("/reopen", (Guid listId, Guid itemId, [AsParameters] TodoServices services, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId, "todos.item.reopen"), services, todo => todo.Reopen(), ct));
        item.MapPut("/assignee", (Guid listId, Guid itemId, AssignItemRequest request, [AsParameters] TodoServices services, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId, "todos.item.assign"), services, todo => todo.AssignTo(request.Assignee, services.Clock.GetUtcNow()), ct))
            .AddEndpointFilter<ValidationFilter<AssignItemRequest>>();
        item.MapPut("/due-date", (Guid listId, Guid itemId, ScheduleItemRequest request, [AsParameters] TodoServices services, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId, "todos.item.schedule"), services, todo => todo.Schedule(request.DueDate), ct));
    }

    private static async Task<Ok<ListSummary[]>> GetListsAsync(TodosDbContext db, CancellationToken ct)
    {
        var lists = await db.Lists
            .OrderBy(list => list.CreatedAt)
            .Select(list => new ListSummary(list.Id, list.Name, list.Items.Count, list.Items.Count(item => item.CompletedAt != null)))
            .ToArrayAsync(ct);
        return TypedResults.Ok(lists);
    }

    private static async Task<Created<ListSummary>> CreateListAsync(CreateListRequest request, [AsParameters] TodoServices services, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity("todos.list.create");
        var list = TodoList.Create(request.Name, services.Clock.GetUtcNow());
        TodosTelemetry.Tag(activity, list.Id);
        services.Db.Lists.Add(list);
        await services.Db.SaveChangesAsync(ct);
        services.Telemetry.ListCreated();
        return TypedResults.Created($"/api/lists/{list.Id}", new ListSummary(list.Id, list.Name, 0, 0));
    }

    private static async Task<Results<Ok<ListDetails>, ProblemHttpResult>> GetListAsync(Guid listId, TodosDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var list = await FindListAsync(db, listId, ct);
        if (list is null)
            return NotFound("list");

        var today = Today(clock);
        var items = list.Items.OrderBy(todo => todo.CreatedAt).Select(todo => ItemView.From(todo, today)).ToArray();
        return TypedResults.Ok(new ListDetails(list.Id, list.Name, items));
    }

    private static async Task<Results<Created<ItemView>, ProblemHttpResult>> AddItemAsync(
        Guid listId, AddItemRequest request, [AsParameters] TodoServices services, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity("todos.item.add", listId);
        var list = await FindListAsync(services.Db, listId, ct);
        if (list is null)
            return NotFound("list");

        var todo = list.AddItem(request.Title, request.DueDate, request.Assignee, services.Clock.GetUtcNow());
        TodosTelemetry.Tag(activity, listId, todo.Id);
        await services.Db.SaveChangesAsync(ct);
        services.Telemetry.ItemAdded();
        return TypedResults.Created($"/api/lists/{listId}/items/{todo.Id}", ItemView.From(todo, Today(services.Clock)));
    }

    private static async Task<Results<Ok<ItemView>, ProblemHttpResult>> ChangeItemAsync(
        ItemRef target, TodoServices services, Action<TodoItem> change, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity(target.Operation, target.ListId, target.ItemId);
        var list = await FindListAsync(services.Db, target.ListId, ct);
        var todo = list?.FindItem(target.ItemId);
        if (todo is null)
            return NotFound("item");

        var wasDone = todo.IsDone;
        change(todo);
        await services.Db.SaveChangesAsync(ct);

        // Counted after the save, and only on a real transition: completing a done item counts nothing.
        if (!wasDone && todo.CompletedAt is { } completedAt)
            services.Telemetry.ItemCompleted(target.ListId, todo.Id, completedAt - todo.CreatedAt);
        else if (wasDone && !todo.IsDone)
            services.Telemetry.ItemReopened(target.ListId, todo.Id);

        return TypedResults.Ok(ItemView.From(todo, Today(services.Clock)));
    }

    private static Task<TodoList?> FindListAsync(TodosDbContext db, Guid listId, CancellationToken ct) =>
        db.Lists.Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, ct);

    private static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private static ProblemHttpResult NotFound(string what) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: $"The {what} does not exist.");

    private readonly record struct ItemRef(Guid ListId, Guid ItemId, string Operation);
}

/// <summary>What every write endpoint needs, bound from the container with [AsParameters].</summary>
internal readonly record struct TodoServices(TodosDbContext Db, TimeProvider Clock, TodosTelemetry Telemetry);
