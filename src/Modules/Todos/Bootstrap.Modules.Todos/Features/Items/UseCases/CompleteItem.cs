using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.complete")]
internal sealed class CompleteItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items/{itemId:guid}/complete", async (ListId listId, ItemId itemId, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("CompleteItem").WithSummary("Marks an item as done. Completing a done item changes nothing.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    [WithoutValidator("Two typed ids bound from the route: there is no field to get wrong.")]
    internal sealed record Command(
        [property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, [property: SpanTag(TodosTelemetry.ItemIdTag)] ItemId ItemId) : ICommand<ItemView>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            db.ChangeItemAsync(command.ListId, list => list.CompleteItem(command.ItemId, CompletedAt.Now(clock)), clock, cancellationToken);
    }
}
