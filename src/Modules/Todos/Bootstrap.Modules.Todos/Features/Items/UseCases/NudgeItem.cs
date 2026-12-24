using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Items.UseCases;

[UseCase("todos.item.nudge")]
internal sealed class NudgeItem : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists/{listId:guid}/items/{itemId:guid}/nudge", async (ListId listId, ItemId itemId, ICommandHandler<Command, ItemView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(listId, itemId), ct)).ToHttp(item => TypedResults.Ok(item)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ItemsNudge).WithName("NudgeItem").WithSummary("Nudges the assignee of an overdue item by mail, at most once a day.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    [WithoutValidator("The list and the item come from the route as typed ids, and the item itself says whether it can be nudged.")]
    internal sealed record Command(
        [property: SpanTag(TodosTelemetry.ListIdTag)] ListId ListId, [property: SpanTag(TodosTelemetry.ItemIdTag)] ItemId ItemId) : ICommand<ItemView>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ItemView>
    {
        public Task<Result<ItemView>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            db.ChangeItemAsync(command.ListId, list => list.NudgeItem(command.ItemId, OccurredAt.Now(clock)), clock, cancellationToken);
    }
}
