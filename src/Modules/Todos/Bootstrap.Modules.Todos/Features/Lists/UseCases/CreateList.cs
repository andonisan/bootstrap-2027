using System.ComponentModel.DataAnnotations;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;

namespace Bootstrap.Modules.Todos.Features.Lists.UseCases;

internal sealed class CreateList : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists", async (Request request, ICommandHandler<Command, ListSummary> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(request.Name), ct)).ToHttp(list => TypedResults.Created($"/api/lists/{list.Id}", list)))
            .AddEndpointFilter<ValidationFilter<Request>>()
            .WithTags("Todos").WithName("CreateList").WithSummary("Creates an empty list.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request([property: Required, StringLength(ListName.MaxLength)] string Name);

    internal sealed record Command(string Name) : ICommand<ListSummary>;

    internal sealed class Handler(TodosDbContext db, TimeProvider clock, TodosTelemetry telemetry) : ICommandHandler<Command, ListSummary>
    {
        public async Task<Result<ListSummary>> HandleAsync(Command command, CancellationToken cancellationToken)
        {
            using var activity = TodosTelemetry.StartActivity("todos.list.create");
            var created = await ListName.Create(command.Name).ThenAsync(name =>
            {
                var list = TodoList.Create(name, CreatedAt.Now(clock));
                TodosTelemetry.Tag(activity, list.Id.Value);
                db.Lists.Add(list);
                return db.SaveAsync(list, TodosErrors.ListChanged, cancellationToken);
            });
            if (created is TodoList)
                telemetry.ListCreated();
            return created.Then<TodoList, ListSummary>(list => new ListSummary(list.Id.Value, list.Name.Value, 0, 0));
        }
    }
}
