using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Features.Lists.UseCases;

[UseCase("todos.lists.get")]
internal sealed class GetLists : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/lists", async (IQueryHandler<Query, ListSummary[]> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Query(), ct)).ToHttp(lists => TypedResults.Ok(lists)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsRead).WithName("GetLists").WithSummary("Every list, oldest first, with how many items it has and how many are done.");

    internal sealed record Query : IQuery<ListSummary[]>;

    internal sealed class Handler(TodosDbContext db) : IQueryHandler<Query, ListSummary[]>
    {
        public async Task<Result<ListSummary[]>> HandleAsync(Query query, CancellationToken cancellationToken)
        {
            var lists = await db.Lists
                .OrderBy(list => list.CreatedAt)
                .Select(list => new { list.Id, list.Name, ItemCount = list.Items.Count, DoneCount = list.Items.Count(item => item.CompletedAt != null) })
                .ToArrayAsync(cancellationToken);
            return lists.Select(list => new ListSummary(list.Id.Value, list.Name.Value, list.ItemCount, list.DoneCount)).ToArray();
        }
    }
}
