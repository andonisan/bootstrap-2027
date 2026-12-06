using System.ComponentModel.DataAnnotations;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

internal sealed class AssignItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/lists/{listId:guid}/items/{itemId:guid}/assignee", async (ListId listId, ItemId itemId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId, request.Assignee), ct)).ToHttp(item => TypedResults.Ok(item)))
            .AddEndpointFilter<ValidationFilter<Request>>()
            .WithTags("Todos").WithName("AssignItem").WithSummary("Sets or clears an item's assignee.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request([property: StringLength(Domain.Assignee.MaxLength)] string? Assignee);

    internal sealed record Command(ListId ListId, ItemId ItemId, string? Assignee) : ICommand<ItemView>;

    internal sealed class Handler(ItemChanges changes, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            changes.ApplyAsync("todos.item.assign", command.ListId, command.ItemId,
                list => AssigneeChoice.Create(command.Assignee).Then(choice => list.AssignItem(command.ItemId, choice, OccurredAt.Now(clock))), cancellationToken);
    }
}
