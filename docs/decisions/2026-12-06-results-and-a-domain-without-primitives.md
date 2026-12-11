---
id: results-and-a-domain-without-primitives
title: "Result for expected failures, a domain without primitives, one door per aggregate"
status: accepted
date: 2026-12-06
supersedes: [modules-and-validation]
superseded-by: null
enforced-by: [api-build, test-analyzers, test-unit, test-functional, test-architecture, specs, sbom]
scope: [src/Bootstrap.Server/Program.cs, "src/Modules/**", "src/Bootstrap.BuildingBlocks/Results/**", "src/Bootstrap.BuildingBlocks/Domain/**", "src/Bootstrap.BuildingBlocks/Http/**", "src/Bootstrap.BuildingBlocks/Modules/**", "src/Bootstrap.BuildingBlocks/Persistence/**", "src/Bootstrap.Analyzers/**", BannedSymbols.txt, code-patterns.globalconfig, license-policy.json, "tests/Bootstrap.ArchitectureTests/**"]
modules: [Todos, Notifications]
tags: [architecture, modules, domain, validation, analyzers]
---

# Result for expected failures, a domain without primitives, one door per aggregate

## Context

[Modules and validation](2026-12-05-modules-and-validation.md) had the domain throw `DomainRuleException` for a broken rule and an exception handler turn it into a 422. An exception for something the business expects hides the failure from the signature: nothing tells the caller of `TodoList.AddItem` that a list can be full. The entities exposed `Guid`, `string`, `bool` and `DateTimeOffset`, so a list id could be passed where an item id was meant, and an entity accepted a title of any length without checking it. Any endpoint could change an item without its list, and two requests that added an item to the same list at once could both pass the limit of 200.

C# 15 brings unions and closed hierarchies. They compile with `LangVersion` `latest` on .NET 11 (SDK 11.0.100), with no preview flag.

## Decision

### Throw, return a Result, or neither

Oskar Dudycz's rule from "Should you throw, return a result, or neither?":

- **Result** for a failure the business expects: a list that is full, a name that is empty, an item that does not exist, a list someone else changed first. The signature says it can fail, and the caller has to handle both cases.
- **Throw** for a bug or the infrastructure: a default `Result`, seed data that breaks a rule, the database down. The exception handler answers all of them with a 500.
- **Neither** for a command that is idempotent and cannot fail: completing a done item leaves it as it is and returns it.

### Result and Error

- `Result<T>` is a union, `union Result<T>(T, Error)`, in `Bootstrap.BuildingBlocks.Results`. A switch over it has an arm for the value, one for the error and one for `null`. The `null` arm catches `default(Result<T>)`, which is a bug. CQS010, an error, forbids a discard, `var` or `default` arm. With it, a new case breaks every switch that does not handle it.
- `Error` is a closed record hierarchy: `NotFound`, `Conflict`, `Validation` (with the field) and `Rule`. The compiler checks a switch over an error without a discard arm. Its `Code` is a constant `{entity}.{description}`, such as `list.full`, kept in `TodosErrors.Codes`. A `Rule` holds it as a `RuleCode`, a static readonly field of `TodosErrors.Rules`. The ProblemDetails type, the `rule` label of `bootstrap.domain_rules.broken` and the log all use it. The codes match the rules the API already answered with, and `urn:bootstrap:rule:list.full` stayed the same.
- A Result never crosses the wire. ASP.NET Core 11 would answer 200 with the union serialized, unions do not bind from a route, a query or a header, and OpenAPI would draw it as an `anyOf`. One `ToHttp` in `Bootstrap.BuildingBlocks.Http` translates it: the value into the endpoint's typed result, `NotFound` into 404, `Conflict` into 409 (`urn:bootstrap:conflict:{code}`), `Validation` into a 400 ValidationProblem and `Rule` into 422 (`urn:bootstrap:rule:{code}`). CQS011, an error, flags an endpoint handler that returns a Result, or a Task of one. If an error ever has to be part of a contract, it gets a discriminator then.
- `Then`, `ThenAsync`, `OrError` and `OrThrow` chain results without unwrapping them by hand. `OrThrow` is for values written in the code, such as the development seed: an error there is a bug.
- `DomainRuleException` and its handler are gone. The 422, its type, the counter `bootstrap.domain_rules.broken` and the `DomainRuleBroken` log stay: the use case telemetry counts an `Error.Rule` from its `RuleCode`.
- A typed outcome per operation (`Outcome<T, TError>` with only the errors that operation can return) is the next step, when a caller needs to know which errors are possible. Today every caller translates every error the same way.

### A domain without primitives

- DDD001, an error: in `Bootstrap.Modules.<Name>.Domain`, no non-private member of an entity, an aggregate or a domain event (properties, fields, parameters, returns, constructors) uses `string`, `Guid`, `bool`, a number, `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly` or `TimeSpan`, also not inside a nullable, an array or a generic argument. Constants, static helper classes and enums are exempt, and so is the inside of a value object, which exposes its primitive through `Value` only.
- Typed ids: `ListId` and `ItemId` are `readonly record struct`s over a version 7 Guid. A route binds them through `IParsable`. The `:guid` route constraint keeps the OpenAPI parameter a string with format `uuid`.
- Value objects: `ListName`, `Title`, `Assignee`, `DueDate`, `CreatedAt`, `CompletedAt`, `OccurredAt`, and in Notifications `Recipient`, `Subject`, `Body`, `SentAt`, `NotificationId` and `MessageId`. One with rules has a factory that returns a Result (`Title.Create`). The rest have a `From`. The state of an item is `ItemState` (Open or Done), not a `bool`, and whether it is overdue is `DueStatus`.
- `IValueObject<TSelf, TValue>` with a static `FromStore` lets EF Core store every value object of a module as its primitive by convention, in `ConfigureConventions`. The columns keep their types. `FromStore` skips the value object's rules, because only a value that passed them was saved. The migration test (below) proves it for every value object.
- The contracts, the persistence and the endpoints keep primitives, because there the domain meets JSON and SQL. The integration events in `Bootstrap.Modules.<Name>.Contracts` still hold `Guid` and `string`.
- An item is overdue once the day after its due date has begun in UTC. The unit tests check one tick before that instant, the instant and one tick after, with `FakeTimeProvider`.

### One door per aggregate

- `TodoList` is the aggregate root and the only way in. `Item` derives `Entity`, not `AggregateRoot`; its changes are `internal` and return the event they raise, and the list raises it. `TodoList.CompleteItem`, `ReopenItem`, `AssignItem` and `SetItemDueDate` return `Result<Item>`, `NotFound` when the item is not in the list.
- DDD002, an error, flags a call to a non-public method of a child entity from outside its namespace, and a public method of a child entity that returns nothing, which can only be a change. Test code is exempt.
- Items stay inside the list's aggregate because one invariant spans both. A list holds at most 200 items, and the list counts them while it adds one. `Item` becomes an aggregate of its own when a rule about one item does not need the list, when a list grows past what one load holds, or when people editing items of one list get 409s often. Then the limit becomes a check at save time or a count kept apart, and an item references its list by `ListId` only.

### Concurrency per aggregate

- `Lists` has a version, `Version`, a shadow property mapped to the row's `xmin` since [PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md): the domain does not see it. `TouchChangedAggregates`, called from `SaveChanges`, marks an unchanged root as modified when one of its entities changed, so every save of an item updates the list's row and checks its version. Of two requests that add an item to a list with 199, one saves and the other gets 409 or 422; of two that read the list at once, the second save is a 409.
- `SaveAsync` turns `DbUpdateConcurrencyException` into the module's `Conflict` error, which `ToHttp` answers with 409. The API takes no `If-Match` yet, and the client doesn't send a version.

### Time

- Microsoft.CodeAnalysis.BannedApiAnalyzers, with RS0030 an error in `code-patterns.globalconfig`, reads `BannedSymbols.txt` at the root: `DateTime.Now`, `UtcNow` and `Today`, `DateTimeOffset.Now` and `UtcNow`, `TimeZoneInfo.Local`, `Stopwatch.StartNew` and `Task.Delay` without a `TimeProvider`. The time comes from an injected `TimeProvider`. The same file takes any later ban, each with what to use instead.
- The tests use `FakeTimeProvider` (Microsoft.Extensions.TimeProvider.Testing) instead of a clock of their own.

### The safety net

- A unit test per module DbContext fails when the EF Core model has changes without a migration (`HasPendingModelChanges`). A value object or a converter that changes the schema fails it.
- The service provider validates on build and validates scopes in every environment, not only in Development.
- The app validates its options types when it starts, with a FluentValidation validator per options type (`ValidateWith`, since [use cases behind decorators](2026-12-06-use-cases-behind-decorators.md)) and `ValidateOnStart`. OPT001, an error, flags an `AddOptions<T>()` chain without `ValidateOnStart`.
- A ProblemDetails includes `traceId`, the trace id the Aspire dashboard searches by, and `instance`, the path.
- ASP.NET Core 11 emits its own server spans under the source `Microsoft.AspNetCore`, with `http.route` and the other semantic conventions, and its own metrics under `Microsoft.AspNetCore.*`. A local check showed the span and its tags with no instrumentation package. The service defaults add that source and those meters, and drop OpenTelemetry.Instrumentation.AspNetCore; a processor leaves `/health` and `/alive` out of the traces, as the package's filter did.

### What stays from modules and validation

- The server lists its modules in `Program.cs`. A module is one project whose only public type is its module class, with its layers as folders checked by ArchUnitNET.
- Request fields are validated with DataAnnotations through `ValidationFilter<T>`, with the limits taken from the value objects (`Title.MaxLength`). A failure is a 400 ValidationProblem. The next phase replaced it with a validator per command that calls the value objects' factories, in [use cases behind decorators](2026-12-06-use-cases-behind-decorators.md).
- The server migrates each module at startup and seeds in Development.

### Packages left out

Ardalis.GuardClauses, Ardalis.Specification and Ardalis.SmartEnum moved to a commercial licence in October 2026. None is used: guards are `ArgumentException.ThrowIf*` or a value object's factory, queries are LINQ in the endpoint that needs them, and a closed set is an enum or a closed hierarchy. `license-policy.json` denies them, and the `sbom` step fails if one arrives.

## Enforced by

| Rule | What | Step |
| --- | --- | --- |
| OPT001 | `AddOptions<T>()` without `ValidateOnStart` | `api-build`; its tests in `test-analyzers` |
| RS0030 | A banned API from `BannedSymbols.txt` | `api-build` |
| DDD001 | A primitive in an entity, an aggregate or a domain event | `api-build`; `test-analyzers` |
| DDD002 | A child entity changed from outside its aggregate | `api-build`; `test-analyzers` |
| CQS010 | A switch over a Result with a catch-all arm | `api-build`; `test-analyzers` |
| CQS011 | An endpoint that returns a Result | `api-build`; `test-analyzers` |
| Migrations | The model matches the migrations, per module | `test-unit` |
| Behaviour | 404, 409, 422, `traceId` and `instance`, two concurrent additions | `test-functional`, `specs` |

## Consequences

- Adding a field to an entity means a value object or an enum, a convention that stores it, and a migration only if the column changes.
- The 409 is new in the OpenAPI document of every endpoint that changes a list. The rest of the document stayed the same.
- An endpoint reads a bit longer: it chains results instead of letting an exception fly. In exchange, a reader of `TodoList` sees every way a change can fail.
