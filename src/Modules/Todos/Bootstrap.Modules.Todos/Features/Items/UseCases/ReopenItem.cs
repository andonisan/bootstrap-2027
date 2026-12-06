using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

internal sealed class ReopenItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items/{itemId:guid}/reopen", async (ListId listId, ItemId itemId, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").WithName("ReopenItem").WithSummary("Marks a done item as not done.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);

    internal sealed record Command(ListId ListId, ItemId ItemId) : ICommand<ItemView>;

    internal sealed class Handler(ItemChanges changes) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            changes.ApplyAsync("todos.item.reopen", command.ListId, command.ItemId, list => list.ReopenItem(command.ItemId), cancellationToken);
    }
}
