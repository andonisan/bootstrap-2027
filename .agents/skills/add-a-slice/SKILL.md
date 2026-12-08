---
name: add-a-slice
description: |
  Add one use case to a module: a route, a command or a query, its validator and its handler, in one file under Features/<Area>/UseCases/. Use for "add an endpoint", "add a use case", "a new command" or "a new query", and when a plan lists a new use case.
---

# Add a slice

A use case is one file, `src/Modules/<Name>/Bootstrap.Modules.<Name>/Features/<Area>/UseCases/<UseCase>.cs`, with everything nested in one class. The reference to copy is `Features/Lists/UseCases/CreateList.cs` in Todos. Why it looks like this, in [Use cases behind decorators](../../../docs/decisions/2026-12-06-use-cases-behind-decorators.md).

## Before

1. Run `node scripts/check-decisions.mjs --for src/Modules/<Name>/` and read what it lists.
2. Call the use case by the glossary's verb and noun (`src/Modules/<Name>/GLOSSARY.md`). Its span name is `<module>.<entity>.<action>`, lower case, `_` between words: `todos.item.set_due_date`.
3. Decide whether it is a **command** (it changes state) or a **query** (it reads). A command returns nothing useful, or what it created when the response needs it (a 201 with a body), and a query doesn't change state.

## The file

```csharp
[UseCase("<module>.<entity>.<action>")]
internal sealed class <UseCase> : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPost("/api/...", async (Request request, ICommandHandler<Command, TValue> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(...), ct)).ToHttp(value => TypedResults.Ok(value)))
            .WithTags("<Module>").WithName("<UseCase>").WithSummary("...")
            .RequirePermission(<Module>Permissions.<Permission>);

    internal sealed record Request([property: MaxText(<ValueObject>.MaxLength)] string Field);

    internal sealed record Command([property: SpanTag(<Module>Telemetry.<Id>Tag)] <Id> Id, string Field) : ICommand<TValue>;

    internal sealed class Validator : AbstractValidator<Command>
    {
        public Validator() => RuleFor(command => command.Field).Creates(<ValueObject>.Create);
    }

    internal sealed class Handler(<Module>DbContext db, TimeProvider clock) : ICommandHandler<Command, TValue>
    {
        public async Task<Result<TValue>> HandleAsync(Command command, CancellationToken cancellationToken) => ...;
    }
}
```

- **The endpoint** takes route values, its `Request`, a `CancellationToken` and its own handler, nothing else (CQS004). It translates the Result with `ToHttp` (CQS011). It maps its route here and nowhere else (CQS005), with `RequirePermission` or `AllowAnonymous` in its chain (CQS012), and `WithIdempotencyKey` when it answers 201 Created (CQS013).
- **The permission** is one of the module's (`TodosPermissions`): read for a query, write for a command, unless the plan names another. A new permission is a field there, registered in the module, with the roles that grant it. An endpoint without a permission or `AllowAnonymous` refuses every caller, and `EndpointAuthorizationTests` fails (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`). The handler never sees the user.
- **The validator** calls the value object's factory: `.Creates(Title.Create)`. The rule is written in the factory, never in the validator. A command whose fields cannot be wrong (typed ids from the route) has `[WithoutValidator("why")]` instead (CQS009).
- **The handler** is named `Handler` and nested in the use case (CQS003, `UseCaseTests`). It loads the aggregate, calls a method of its root, saves with `SaveAsync`, and returns an `Error` for a failure the business expects. It never throws (CQS008). It doesn't open a span or count anything (CQS007): the decorator does the span and the duration, and a business metric is a handler of the domain event the change raises (`TodosProbe`).
- **A query handler** reads with `AsNoTracking` or a projection and doesn't write (CQS006, `UseCaseTests.Every_query_reads_without_tracking_what_it_reads`).
- **A use case doesn't use a type of another use case** (`UseCaseTests`). What two use cases share goes in `Features/<Area>/` (`ItemView`).
- **Span tags** are the `[SpanTag]` properties of the command or query, ids only, never text a user typed.

`AddUseCases` registers the handler, its decorators and the validator by the module's assembly, and `MapUseCases` maps the route: nothing else to register.

## Then

1. Add the span name to `observability/telemetry-catalog.json`; `UseCaseTests` fails without it, and `TelemetryTests` fails when it is not emitted.
2. Write the tests: a functional test in `tests/Bootstrap.Modules.<Name>.FunctionalTests` for the route (status, body and the ProblemDetails of each failure), and unit tests in `tests/Bootstrap.UnitTests` for any new rule in the domain. They run against PostgreSQL. Never mock the `DbContext`.
3. Run `node scripts/model.mjs` to regenerate `docs/model/`, the contracts and the catalog, and check that `docs/contracts/openapi.json` changed only by the new route.
4. Run `aspire do ci`, or the steps it touches: `api-build`, `test-analyzers`, `test-architecture`, `test-unit`, `test-functional`, `specs`, `model`.
