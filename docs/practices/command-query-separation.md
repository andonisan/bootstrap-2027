---
id: command-query-separation
title: "Command-query separation"
decisions: [use-cases-behind-decorators]
rules: [CQS006]
steps: [api-build, test-analyzers, test-functional]
---

# Command-query separation

## Essence

A command changes state, and a query reads it without changing anything. One model serves both. This is command-query separation, and it stops short of CQRS, which would split the model in two.

## The problem it solves here

A query that writes is a surprise for its caller: a page load that marks something as read, or a cache warmed by a `GET` that changes a row. In this repository a query handler only reads, and the endpoint that calls it can be retried or cached without a second thought.

## Sketch

```csharp
internal sealed record Query(ListId Id) : IQuery<ListView>;           // reads
internal sealed record Command(string Name) : ICommand<ListSummary>;  // changes, and may give back what it created
```

[`GetList.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/Lists/UseCases/GetList.cs) is a query, and [`CreateList.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/Lists/UseCases/CreateList.cs) a command.

## The cost

A command that has to answer with what it made breaks the strict rule. Martin Fowler's exception stands by design: `CreateList` and `AddItem` give back the list and the item for their 201, and `ICommand<TValue>` allows it.

## The signal that it is missing

A `Get` method that saves. A read endpoint that is unsafe to retry. Handlers named `Process` or `Handle` with no hint of whether they change anything.

## When not to apply it

When a read must record that it happened, such as an audit of who read a record, the read is also a change. Make it a command, named for what it records.

## What enforces it

- CQS006, an error in `api-build`: a query handler that calls `SaveChanges`, `Add`, `Remove`, `ExecuteUpdate` or the rest. Its tests run in `test-analyzers`.
- `UseCaseTests` in `test-functional` runs each query handler on a real list and checks that its `DbContext` doesn't track an entity afterwards.

## Where it comes from

Martin Fowler, ["CommandQuerySeparation"](https://martinfowler.com/bliki/CommandQuerySeparation.html), after Bertrand Meyer. Milan Jovanović, ["Stop conflating CQRS and MediatR"](https://www.milanjovanovic.tech/blog/stop-conflating-cqrs-and-mediatr).

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md).
