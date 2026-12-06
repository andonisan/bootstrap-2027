using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.reopen")]
internal sealed class ReopenItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items/{itemId:guid}/reopen", async (ListId listId, ItemId itemId, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("ReopenItem").WithSummary("Marks a done item as not done.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    [WithoutValidator("The list and the item come from the route as typed ids, and reopening an open item is allowed: nothing to refuse.")]
    internal sealed record Command(
        [property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, [property: SpanTag(TodosTelemetry.ItemIdTag)] ItemId ItemId) : ICommand<ItemView>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            db.ChangeItemAsync(command.ListId, list => list.ReopenItem(command.ItemId, OccurredAt.Now(clock)), clock, cancellationToken);
    }
}
