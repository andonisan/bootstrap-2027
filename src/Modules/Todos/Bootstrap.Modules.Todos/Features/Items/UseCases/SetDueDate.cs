using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.set_due_date")]
internal sealed class SetDueDate : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/lists/{listId:guid}/items/{itemId:guid}/due-date", async (ListId listId, ItemId itemId, Request request, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId, request.DueDate), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("SetItemDueDate").WithSummary("Sets or clears an item's due date. Behind the due-dates flag: 404 while it is off.")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .RequireFlag(TodosFlags.DueDates);

    internal sealed record Request(DateOnly? DueDate);

    [WithoutValidator("Typed ids from the route and a date JSON already parsed; any day, or none, is a due date.")]
    internal sealed record Command(
        [property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, [property: SpanTag(TodosTelemetry.ItemIdTag)] ItemId ItemId, DateOnly? DueDate) : ICommand<ItemView>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            db.ChangeItemAsync(command.ListId, list => list.SetItemDueDate(command.ItemId, Domain.DueDate.From(command.DueDate)), clock, cancellationToken);
    }
}
