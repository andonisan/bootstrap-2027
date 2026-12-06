using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

internal sealed class SetDueDate : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/lists/{listId:guid}/items/{itemId:guid}/due-date", async (ListId listId, ItemId itemId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId, request.DueDate), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").WithName("SetItemDueDate").WithSummary("Sets or clears an item's due date. Behind the due-dates flag: 404 while it is off.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .RequireFlag(TodosFlags.DueDates);

    internal sealed record Request(DateOnly? DueDate);

    internal sealed record Command(ListId ListId, ItemId ItemId, DateOnly? DueDate) : ICommand<ItemView>;

    internal sealed class Handler(ItemChanges changes) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            changes.ApplyAsync("todos.item.set_due_date", command.ListId, command.ItemId,
                list => list.SetItemDueDate(command.ItemId, Domain.DueDate.From(command.DueDate)), cancellationToken);
    }
}
