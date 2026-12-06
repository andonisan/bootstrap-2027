using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Endpoints;

internal static class ListEndpoints
{
    public static async Task<Ok<ListSummary[]>> GetListsAsync(TodosDbContext db, CancellationToken ct)
    {
        var lists = await db.Lists
            .OrderBy(list => list.CreatedAt)
            .Select(list => new { list.Id, list.Name, ItemCount = list.Items.Count, DoneCount = list.Items.Count(item => item.CompletedAt != null) })
            .ToArrayAsync(ct);
        return TypedResults.Ok(lists.Select(list => new ListSummary(list.Id.Value, list.Name.Value, list.ItemCount, list.DoneCount)).ToArray());
    }

    public static async Task<Results<Created<ListSummary>, ProblemHttpResult>> CreateListAsync(
        CreateListRequest request, [AsParameters] TodosServices services, CancellationToken ct)
    {
        using var activity = TodosTelemetry.StartActivity("todos.list.create");
        var created = await ListName.Create(request.Name).ThenAsync(name =>
        {
            var list = TodoList.Create(name, CreatedAt.Now(services.Clock));
            TodosTelemetry.Tag(activity, list.Id.Value);
            services.Db.Lists.Add(list);
            return services.Db.SaveAsync(list, TodosErrors.ListChanged, ct);
        });
        if (created is TodoList)
            services.Telemetry.ListCreated();
        return created.ToHttp(list => TypedResults.Created($"/api/lists/{list.Id}", new ListSummary(list.Id.Value, list.Name.Value, 0, 0)));
    }

    public static async Task<Results<Ok<ListDetails>, ProblemHttpResult>> GetListAsync(ListId listId, TodosDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var found = (await FindAsync(db, listId, ct)).OrError(TodosErrors.ListNotFound);
        return found.ToHttp(list => TypedResults.Ok(new ListDetails(
            list.Id.Value, list.Name.Value, [.. list.Items.OrderBy(item => item.CreatedAt.Value).Select(item => ItemView.From(item, clock))])));
    }

    /// <summary>The list with its items, tracked, or null.</summary>
    public static Task<TodoList?> FindAsync(TodosDbContext db, ListId listId, CancellationToken ct) =>
        db.Lists.Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, ct);
}
