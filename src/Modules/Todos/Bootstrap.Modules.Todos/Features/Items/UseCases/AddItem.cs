using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using FluentValidation;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.add")]
internal sealed class AddItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items", async (ListId listId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, request.Title, request.DueDate, request.Assignee), ct))
                    .ToHttp(item => TypedResults.Created($"/api/lists/{listId}/items/{item.Id}", item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("AddItem").WithSummary("Adds an item to a list, with an optional due date and assignee.")
            .WithIdempotencyKey<TodosDbContext, Request>()
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request(
        [property: MaxText(Domain.Title.MaxLength)] string Title,
        DateOnly? DueDate,
        [property: MaxText(Domain.Assignee.MaxLength)] string? Assignee);

    internal sealed record Command([property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, string Title, DateOnly? DueDate, string? Assignee) : ICommand<ItemView>;

    internal sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(command => command.Title).Creates(Domain.Title.Create);
            RuleFor(command => command.Assignee).Creates(AssigneeChoice.Create);
        }
    }

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public async Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            (await (await db.FindListAsync(command.ListId, cancellationToken)).OrError(TodosErrors.ListNotFound)
                .Then(list => ItemDraft.Create(command.Title, command.DueDate, command.Assignee).Then(draft => list.AddItem(draft, CreatedAt.Now(clock))))
                .ThenAsync(item => db.SaveAsync(item, TodosErrors.ListChanged, cancellationToken)))
                .Then<Item, ItemView>(item => ItemView.From(item, clock));
    }
}
