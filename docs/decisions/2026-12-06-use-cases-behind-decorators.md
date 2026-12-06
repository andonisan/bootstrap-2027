---
id: use-cases-behind-decorators
title: "One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [api-build, test-analyzers, test-architecture, test-unit, test-functional, specs, model, mutation-api, e2e]
scope: ["src/Bootstrap.BuildingBlocks/UseCases/**", "src/Bootstrap.BuildingBlocks/Options/**", src/Bootstrap.BuildingBlocks/Persistence/DomainEvents.cs, src/Bootstrap.BuildingBlocks/Domain/IDomainEventHandler.cs, src/Bootstrap.BuildingBlocks/Http/MaxTextAttribute.cs, "src/Modules/*/Bootstrap.Modules.*/Features/**", "src/Modules/Todos/Bootstrap.Modules.Todos/Telemetry/**", src/Bootstrap.Server/ApiContract.cs, "src/Bootstrap.Analyzers/UseCase*.cs", observability/telemetry-catalog.json, tests/Bootstrap.UnitTests/TestDatabase.cs, "tests/Bootstrap.Modules.*.FunctionalTests/ModuleDatabase.cs", ".agents/skills/add-a-slice/SKILL.md"]
modules: [Todos, Notifications]
tags: [architecture, modules, validation, telemetry, analyzers, testing]
---

# One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database

## Context

[Result, value objects and one door per aggregate](2026-12-06-results-and-a-domain-without-primitives.md) left three things for this phase. The endpoints validated their requests with DataAnnotations through `ValidationFilter<T>`, so a title's limit was written twice: once in `Title.Create` and once in an attribute. Each endpoint opened its own span and counted its own metrics by hand, so a new endpoint could forget either. And the tests of the outbox, the inbox and the dispatcher ran on EF Core InMemory, which lacks transactions, row versions and SQL. A test can pass there and fail on a real database (Jimmy Bogard, «Avoid In-Memory Databases for Tests»).

The first commit of this phase moved Todos to slices with its behaviour unchanged: one file per use case in `Features/<Area>/UseCases/`, the endpoint injecting only its handler. This decision covers the second commit, the behaviour behind that structure.

## Decision

### A use case is one file

`Features/<Area>/UseCases/<UseCase>.cs` holds a class that is an `IUseCase`, carries `[UseCase("todos.item.complete")]`, and nests its route (`AddRoutes`), its `Request`, its `Command` or `Query`, its `Validator` and its `Handler`. `CreateList` is the reference to copy, and the [`add-a-slice`](../../.agents/skills/add-a-slice/SKILL.md) skill copies it. What two use cases share (`ItemView`, `ItemChanges`) sits in `Features/<Area>/`. A use case never uses a type of another use case.

The endpoint takes route values, its `Request`, a `CancellationToken` and its own `ICommandHandler<TCommand, TValue>` or `IQueryHandler<TQuery, TValue>`. There is no `ISender` and no MediatR: the endpoint states the one handler it calls, the compiler checks it, and «go to definition» lands on it.

A command changes state and a query reads it, and one model serves both: this is command-query separation (Bertrand Meyer), not CQRS, which would split the model. Martin Fowler's exception in «CommandQuerySeparation» stands by design: a command may give back what it created, as `CreateList` and `AddItem` give back the list and the item for their 201. `ICommand<TValue>` allows it, so no rule needs a suppression.

### Decorators, in the container

`AddUseCases(assembly)` registers each handler of a module with two decorators in front, as keyed services so `ValidateOnBuild` checks the whole chain at startup:

1. **Telemetry**, which the endpoint gets. It opens the span named after `[UseCase]`, from the module's `ActivitySource` (named after its assembly), tags it with the request's `[SpanTag]` properties (ids, never text a user typed), and records `bootstrap.use_case.duration` in seconds with the labels `use_case` and `outcome` (`ok`, `not_found`, `conflict`, `validation`, `rule`, `exception`). On an error it sets the span's status and `error.type`, and logs `UseCaseFailed` once. A success doesn't log.
2. **Validation**, commands only. It runs the command's validators and answers the first failure as `Error.Validation` on its field; the handler does not run, and nothing throws.
3. **The handler.**

A query has no validation decorator: what it reads comes from the route, as typed ids.

The business metrics stay in `TodosTelemetry`, but no handler calls it. The domain raises `ListCreated`, `ItemAdded`, `ItemCompleted` (with when the item was added) and `ItemReopened`; the DbContext takes the events before the outbox does, saves, and then hands them to the module's `IDomainEventHandler<T>`s, here `TodosProbe` (the Domain Probe of Pete Hodgson's «Domain-Oriented Observability»). A save that fails doesn't publish. Each handler runs inside the request: it is quick, and it can't fail the save. A `DbContext` built outside the app, as a migration or a test builds one, has no app services and publishes nothing. A completion of a done item doesn't raise an event, and isn't counted. The integration events of Notifications and their handlers are unchanged.

### FluentValidation, one source for each rule

Each command has one `AbstractValidator`, nested in its use case, whose rules call the value objects' factories: `RuleFor(c => c.Title).Creates(Title.Create)`. The rule and its message are written in the factory, and the validator calls it. A command whose fields cannot be wrong, such as two typed ids from the route, says why in `[WithoutValidator("...")]`. The `Request` keeps `[MaxText(Title.MaxLength)]` for the OpenAPI document only. With it, the published contract keeps its `maxLength`. `ValidationFilter<T>` and every DataAnnotations attribute are gone.

The options types are validated the same way: `OutboxOptionsValidator`, `MessageRetentionOptionsValidator` and `NotificationsOptionsValidator`, registered with `ValidateWith(...)` and still `ValidateOnStart` (OPT001), with the same ranges as before.

FluentValidation 12.2.0 is Apache-2.0 and has no dependencies. ASP.NET Core 10 and 11 have a built-in alternative, `builder.Services.AddValidation()`, which validates DataAnnotations on minimal API parameters through a source generator. It would keep the attributes, so each rule would still be written twice, once in the factory and once in the attribute, and it validates the request at the endpoint, before the handler, where a handler called from somewhere else would not get it. We chose FluentValidation in the decorator so the factory is the only place a rule lives and every caller of a handler goes through it.

### Tests against a real database, emptied with Respawn

The unit tests that need a database, those of the outbox, the inbox, the dispatcher, the retention, the aggregate saves, the Todos outbox mapping and Notifications' handler, run against PostgreSQL (another database until [the move](2026-12-06-postgresql-instead-of-sql-server.md)). `TestDatabase` gives each test class a database of its own on the container that `test-unit` starts, creates the tables from the context's model once, and empties them before each test with Respawn 7.0.0, which is Apache-2.0 and has no dependencies. EF Core InMemory is no longer referenced. No test mocks a `DbContext`.

The functional tests empty the modules' schemas with Respawn before the run (`ModuleDatabase.EmptyAsync`), keeping `__EFMigrationsHistory`, instead of `EnsureDeletedAsync`. Against a database that a previous run left, the server starts without creating the schemas and the roles again. In CI every run starts a new container, where there is nothing to empty.

### Rules that fail the build

Each rule is an error in `Bootstrap.Analyzers`, tested in `tests/Bootstrap.Analyzers.Tests/UseCaseRulesTests.cs`. Test code is exempt.

| Rule | What it refuses |
| --- | --- |
| CQS002 | A command or a query with more than one handler |
| CQS003 | A command, a query or a handler not nested in an `IUseCase` in a `Features.<Area>.UseCases` namespace. A generic handler wraps another one, so it is a decorator and is exempt |
| CQS004 | An endpoint that takes anything but route values, its request, a `CancellationToken` and its own handler |
| CQS005 | A route mapped in a module outside the `AddRoutes` of a use case |
| CQS006 | A query handler that writes (`SaveChanges`, `Add`, `Remove`, `ExecuteUpdate` and the rest) |
| CQS007 | A handler that opens a span, uses a `Meter` or calls a `*Telemetry` |
| CQS008 | A handler that throws |
| CQS009 | A command without a validator and without `[WithoutValidator]` |

CQS001, «a handler is sealed and internal», was in the brief and is left out: `ModuleBoundaryTests` already fails a public type in a module other than the module class, and a sealed handler protects nothing that the container could break. It would be a rule for its own sake.

What one compilation cannot see is checked in the tests:

- `UseCaseTests` in `tests/Bootstrap.ArchitectureTests`: every handler is named `Handler` and nested in a use case under `Features`; every use case has a `[UseCase]` name, unique and listed in `observability/telemetry-catalog.json`. And no type of one use case depends on a type of another (ArchUnitNET).
- `UseCaseTests` in the Todos functional tests, on the server's own container: every endpoint gets the telemetry decorator, then the validation one for a command, then the handler; and every query handler, run on a real list, answers without an error and leaves its `DbContext` with no entity tracked.
- `UseCaseTests` in the unit tests: the span, its tags and status, the duration and its outcome for each kind of error and for an exception. A validation failure is answered before the handler runs.
- `TelemetryTests`: every span and metric of the catalog, `todos.lists.get`, `todos.list.get` and `bootstrap.use_case.duration` included, is emitted with only the labels it declares.

## Measures

The Todos module without its migrations, before the phase (991f582) and after this commit, with complexity from the merged coverage report. The types doubled because each use case nests its request, command or query, validator and handler, each a few lines; the complexity stayed where it was, spread over more and smaller methods:

| | Before | After |
| --- | --- | --- |
| Files | 23 | 31 |
| Lines | 933 | 1068 |
| Lines of code (no blank, comment or using lines) | 594 | 679 |
| Types, nested ones included | 30 | 59 |
| Methods measured | 115 | 138 |
| Cyclomatic complexity, sum and largest method | 175, 8 | 177, 8 |

The building blocks grew by the use case infrastructure: `UseCases/`, `Options/`, `DomainEvents.cs`, `IDomainEventHandler.cs` and `MaxTextAttribute.cs` are 428 lines. The analyzers grew by 304 lines.

Time of each step on this machine (Apple silicon, Docker Desktop), wall clock from `node scripts/verify.mjs --step`, two runs each:

| Step | Before | After |
| --- | --- | --- |
| `test-unit` | 24 s, 23 s (EF Core InMemory) | 52 s, 60 s |
| `test-functional` | 96 s, 73 s (`EnsureDeletedAsync`) | 63 s, 67 s |

The unit tests themselves take about as long as before, 17 to 22 s. The step is slower by the database container it now starts, about 30 s. The functional step did not get faster from Respawn: each run starts a new container, so there is no database to drop or to empty, and the spread between runs is larger than any difference. Respawn pays off when the tests run again against a database that is kept, as on a developer's machine.

## Consequences

- A new use case is one file and a line in the telemetry catalog, and the build tells what is missing: the validator, the name, the span. The skill [`add-a-slice`](../../.agents/skills/add-a-slice/SKILL.md) walks through it, and `refine` and `propose` name the use case and whether it is a command or a query.
- A 400 now has the value object's message ("The item title is required.") instead of the DataAnnotations one ("The Title field is required."). It lists the first failure, not every one. The web shows the first field error, so the e2e test changed with it. A text with spaces around it is trimmed before its length is checked, as the domain always did. The attribute counted the spaces.
- The counters now count what the domain did, wherever it came from: the development seed's lists and items are counted when the server starts, as any other save is.
- The unit tests need a container runtime, like the functional tests: `test-unit` and `mutation-api` start a PostgreSQL and print SKIP without one. `dotnet test` alone on `Bootstrap.UnitTests` fails with a message that says how to run it.
- The OpenAPI document is the same as before the phase: `CreateSchemaReferenceId` names each nested `Request` after its use case, a document transformer orders the paths, and `[MaxText]` keeps each `maxLength`.
- Program.cs lost `public partial class Program;`: ASP.NET Core 11 generates it, and `WebApplicationFactory<Program>` still finds it. The OpenAPI setup moved to `ApiContract.cs`.
