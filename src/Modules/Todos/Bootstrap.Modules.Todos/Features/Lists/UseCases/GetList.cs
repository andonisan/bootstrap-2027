using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.Modules.Todos.Features.Lists.UseCases;

internal sealed class GetList : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/lists/{listId:guid}", async (ListId listId, IQueryHandler<Query, ListDetails> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Query(listId), ct)).ToHttp(value => TypedResults.Ok(value)))
            .WithTags("Todos").WithName("GetList").WithSummary("A list and its items, oldest first, each with whether it is overdue today.")
            .ProducesProblem(StatusCodes.Status404NotFound);

    internal sealed record Query(ListId ListId) : IQuery<ListDetails>;

    internal sealed record ListDetails(Guid Id, string Name, IReadOnlyList<ItemView> Items);

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : IQueryHandler<Query, ListDetails>
    {
        public async Task<Result<ListDetails>> HandleAsync(Query query, CancellationToken cancellationToken) =>
            (await db.FindListAsync(query.ListId, cancellationToken)).OrError(TodosErrors.ListNotFound)
                .Then<TodoList, ListDetails>(list => new ListDetails(
                    list.Id.Value, list.Name.Value, [.. list.Items.OrderBy(item => item.CreatedAt.Value).Select(item => ItemView.From(item, clock))]));
    }
}
