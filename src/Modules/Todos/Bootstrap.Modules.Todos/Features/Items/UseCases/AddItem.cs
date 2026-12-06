using System.ComponentModel.DataAnnotations;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

internal sealed class AddItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items", async (ListId listId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, request.Title, request.DueDate, request.Assignee), ct))
                    .ToHttp(item => TypedResults.Created($"/api/lists/{listId}/items/{item.Id}", item)))
            .AddEndpointFilter<ValidationFilter<Request>>()
            .WithTags("Todos").WithName("AddItem").WithSummary("Adds an item to a list, with an optional due date and assignee.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request(
        [property: Required, StringLength(Domain.Title.MaxLength)] string Title,
        DateOnly? DueDate,
        [property: StringLength(Domain.Assignee.MaxLength)] string? Assignee);

    internal sealed record Command(ListId ListId, string Title, DateOnly? DueDate, string? Assignee) : ICommand<ItemView>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock, TodosTelemetry telemetry) : ICommandHandler<Command, ItemView>
    {
        public async Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken)
        {
            using var activity = TodosTelemetry.StartActivity("todos.item.add", command.ListId.Value);
            var added = await (await db.FindListAsync(command.ListId, cancellationToken)).OrError(TodosErrors.ListNotFound)
                .Then(list => ItemDraft.Create(command.Title, command.DueDate, command.Assignee).Then(draft => list.AddItem(draft, CreatedAt.Now(clock))))
                .ThenAsync(item =>
                {
                    TodosTelemetry.Tag(activity, command.ListId.Value, item.Id.Value);
                    return db.SaveAsync(item, TodosErrors.ListChanged, cancellationToken);
                });
            if (added is Item)
                telemetry.ItemAdded();
            return added.Then<Item, ItemView>(item => ItemView.From(item, clock));
        }
    }
}
