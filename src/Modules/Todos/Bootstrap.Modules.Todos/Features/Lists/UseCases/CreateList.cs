using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using FluentValidation;

namespace Bootstrap.Modules.Todos.Features.Lists.UseCases;

/// <summary>The slice to copy for a new use case: a route, a request, a command with its validator, and a handler.</summary>
[UseCase("todos.list.create")]
internal sealed class CreateList : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/lists", async (Request request, ICommandHandler<Command, ListSummary> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(request.Name), ct)).ToHttp(list => TypedResults.Created($"/api/lists/{list.Id}", list)))
            .WithTags("Todos").RequirePermission(TodosPermissions.ListsWrite).WithName("CreateList").WithSummary("Creates an empty list.")
            .WithIdempotencyKey<TodosDbContext, Request>()
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request([property: MaxText(ListName.MaxLength)] string Name);

    /// <summary>Gives back the list it created: the exception to CQS that a 201 with its body needs.</summary>
    internal sealed record Command(string Name) : ICommand<ListSummary>;

    internal sealed class Validator : AbstractValidator<Command>
    {
        public Validator() => RuleFor(command => command.Name).Creates(ListName.Create);
    }

    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ListSummary>
    {
        public Task<Result<ListSummary>> HandleAsync(Command command, CancellationToken cancellationToken) =>
            ListName.Create(command.Name).ThenAsync(name =>
            {
                var list = TodoList.Create(name, CreatedAt.Now(clock));
                db.Lists.Add(list);
                return db.SaveAsync(new ListSummary(list.Id.Value, list.Name.Value, 0, 0), TodosErrors.ListChanged, cancellationToken);
            });
    }
}
