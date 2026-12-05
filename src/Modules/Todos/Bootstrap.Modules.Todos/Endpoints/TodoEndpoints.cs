using Bootstrap.BuildingBlocks.Http;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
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
        item.MapPost("/complete", (Guid listId, Guid itemId, TodosDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId), db, clock, todo => todo.Complete(clock.GetUtcNow()), ct));
        item.MapPost("/reopen", (Guid listId, Guid itemId, TodosDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId), db, clock, todo => todo.Reopen(), ct));
        item.MapPut("/assignee", (Guid listId, Guid itemId, AssignItemRequest request, TodosDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId), db, clock, todo => todo.AssignTo(request.Assignee, clock.GetUtcNow()), ct))
            .AddEndpointFilter<ValidationFilter<AssignItemRequest>>();
        item.MapPut("/due-date", (Guid listId, Guid itemId, ScheduleItemRequest request, TodosDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeItemAsync(new ItemRef(listId, itemId), db, clock, todo => todo.Schedule(request.DueDate), ct));
    }

    private static async Task<Ok<ListSummary[]>> GetListsAsync(TodosDbContext db, CancellationToken ct)
    {
        var lists = await db.Lists
            .OrderBy(list => list.CreatedAt)
            .Select(list => new ListSummary(list.Id, list.Name, list.Items.Count, list.Items.Count(item => item.CompletedAt != null)))
            .ToArrayAsync(ct);
        return TypedResults.Ok(lists);
    }

    private static async Task<Created<ListSummary>> CreateListAsync(CreateListRequest request, TodosDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var list = TodoList.Create(request.Name, clock.GetUtcNow());
        db.Lists.Add(list);
        await db.SaveChangesAsync(ct);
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
        Guid listId, AddItemRequest request, TodosDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var list = await FindListAsync(db, listId, ct);
        if (list is null)
            return NotFound("list");

        var todo = list.AddItem(request.Title, request.DueDate, request.Assignee, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return TypedResults.Created($"/api/lists/{listId}/items/{todo.Id}", ItemView.From(todo, Today(clock)));
    }

    private static async Task<Results<Ok<ItemView>, ProblemHttpResult>> ChangeItemAsync(
        ItemRef target, TodosDbContext db, TimeProvider clock, Action<TodoItem> change, CancellationToken ct)
    {
        var list = await FindListAsync(db, target.ListId, ct);
        var todo = list?.FindItem(target.ItemId);
        if (todo is null)
            return NotFound("item");

        change(todo);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(ItemView.From(todo, Today(clock)));
    }

    private static Task<TodoList?> FindListAsync(TodosDbContext db, Guid listId, CancellationToken ct) =>
        db.Lists.Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, ct);

    private static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    private static ProblemHttpResult NotFound(string what) =>
        TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: $"The {what} does not exist.");

    private readonly record struct ItemRef(Guid ListId, Guid ItemId);
}
