---
id: one-file-per-use-case
title: "One file per use case"
decisions: [use-cases-behind-decorators]
rules: [CQS002, CQS003, CQS005]
steps: [api-build, test-analyzers, test-architecture]
---

# One file per use case

## Essence

Each use case is one file, `Features/<Area>/UseCases/<UseCase>.cs`, with its route, its request, its command or query, its validator and its handler nested in one class. Whoever reads it finds the whole of it in one place.

## The problem it solves here

Before this phase, a change to completing an item touched an endpoints file, a domain method, a validation attribute and a telemetry call in separate folders. A new endpoint could skip any of them. Now `CompleteItem.cs` is the use case, and the build says what a new one lacks: its validator, its name, its span.

## Sketch

```csharp
[UseCase("todos.list.create")]
internal sealed class CreateList : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) => ...;
    internal sealed record Request(...);
    internal sealed record Command(string Name) : ICommand<ListSummary>;
    internal sealed class Validator : AbstractValidator<Command> { ... }
    internal sealed class Handler(TodosDbContext db, TimeProvider clock) : ICommandHandler<Command, ListSummary> { ... }
}
```

[`CreateList.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/Lists/UseCases/CreateList.cs) is the reference, and the [`add-a-slice`](../../.agents/skills/add-a-slice/SKILL.md) skill copies it.

## The cost

More types, each a few lines: the Todos module went from 30 types to 59 with the same complexity. What two use cases share goes in `Features/<Area>/`, and deciding what is shared is a judgement.

## The signal that it is missing

A folder per technical layer (`Controllers`, `Services`, `Validators`) where one feature is spread over five files. Pull requests for one behaviour that touch many folders.

## When not to apply it

In a library or a module with no use cases of its own, such as the building blocks. In a domain model, which stays in `Domain/` and is shared by every use case of its module.

## What enforces it

These rules are errors in `api-build`, tested in `test-analyzers` (`UseCaseRulesTests`):

- CQS002: a command or a query with more than one handler.
- CQS003: a command, a query or a handler outside an `IUseCase` in a `Features.<Area>.UseCases` namespace.
- CQS005: a route mapped outside the `AddRoutes` of a use case.

`UseCaseTests` in `test-architecture` checks that each use case has a unique `[UseCase]` name listed in the telemetry catalog, and that no use case depends on a type of another.

## Where it comes from

Jimmy Bogard, ["Vertical Slice Architecture"](https://www.jimmybogard.com/vertical-slice-architecture/). Milan Jovanović, ["Where vertical slices fit inside the modular monolith architecture"](https://www.milanjovanovic.tech/blog/where-vertical-slices-fit-inside-the-modular-monolith-architecture).

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md).
