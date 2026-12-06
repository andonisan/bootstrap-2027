using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

internal sealed class CompleteItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items/{itemId:guid}/complete", async (ListId listId, ItemId itemId, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").WithName("CompleteItem").WithSummary("Marks an item as done. Completing a done item changes nothing.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    internal sealed record Command(ListId ListId, ItemId ItemId) : ICommand<ItemView>;

    internal sealed class Handler(ItemChanges changes, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            changes.ApplyAsync("todos.item.complete", command.ListId, command.ItemId,
                list => list.CompleteItem(command.ItemId, CompletedAt.Now(clock)), cancellationToken);
    }
}
