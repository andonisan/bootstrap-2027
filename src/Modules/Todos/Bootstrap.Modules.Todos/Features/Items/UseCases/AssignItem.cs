using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using FluentValidation;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.assign")]
internal sealed class AssignItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/lists/{listId:guid}/items/{itemId:guid}/assignee", async (ListId listId, ItemId itemId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId, request.Assignee), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("AssignItem").WithSummary("Sets or clears an item's assignee.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request([property: MaxText(Domain.Assignee.MaxLength)] string? Assignee);

    internal sealed record Command(
        [property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, [property: SpanTag(TodosTelemetry.ItemIdTag)] ItemId ItemId, string? Assignee) : ICommand<ItemView>;

    internal sealed class Validator : AbstractValidator<Command>
    {
        public Validator() => RuleFor(command => command.Assignee).Creates(AssigneeChoice.Create);
    }

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            db.ChangeItemAsync(command.ListId,
                list => AssigneeChoice.Create(command.Assignee).Then(choice => list.AssignItem(command.ItemId, choice, OccurredAt.Now(clock))), clock, cancellationToken);
    }
}
