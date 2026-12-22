---
id: optimistic-concurrency-per-aggregate
title: "Optimistic concurrency per aggregate"
decisions: [results-and-a-domain-without-primitives]
rules: [CQS016]
steps: [api-build, test-analyzers, test-architecture, test-unit, test-functional, specs]
---

# Optimistic concurrency per aggregate

## Essence

The aggregate root's row has a version column. Each save of the aggregate, a change to a child included, checks that version. The request that loses gets a 409 and can try again.

## The problem it solves here

A pair of requests that added an item to a list with 199 items could both pass the limit of 200, because each read the count before the other saved. Now `Lists` has a version, PostgreSQL's `xmin`, and `TouchChangedAggregates` marks the list as modified when one of its items changed. Of that pair, one saves and the other gets 409 or 422.

## Sketch

```csharp
builder.Property<uint>(Version).IsRowVersion();   // xmin, a shadow property: the domain does not see it
```

The column is set in [`TodoListConfiguration.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/Configurations/TodoListConfiguration.cs). `SaveAsync` turns `DbUpdateConcurrencyException` into the module's `Conflict` error, and `ToHttp` answers it with 409.

## The cost

A person who edits one item can lose to another who edited a different item of the same list. The lists' endpoints take no `If-Match`, so a client cannot say which version of a list it read, and a stale screen is only caught at the save.

## The signal that it is missing

A limit or a uniqueness rule checked in code that a burst of requests breaks. Lost updates that nobody can reproduce on a laptop.

## When not to apply it

For data with no invariant across rows, the last write can overwrite the earlier one. For contention that is the normal case and not the exception, a lock or a queue fits better than 409s in a loop. An aggregate written once and never changed, as a notification sent or a row of the flags' audit, has no update to lose.

## What enforces it

- `AggregateConcurrencyTests` in `test-architecture` reads each module's model snapshot: every aggregate root with a non-private method or setter has a concurrency token, and the roots without one (`FlagChange`, `Notification`) are the ones written once.
- `AggregateSavesTests` in `test-unit`, against PostgreSQL.
- CQS016 fails `api-build` when code under `Features/<Area>/UseCases` calls `SaveChanges` or `SaveChangesAsync` of a `DbContext`: a use case saves with `SaveAsync`, which turns a stale version into its conflict `Error`. Its tests are in `UseCaseValidatorTests`, in `test-analyzers`.
- The functional tests in `test-functional` and the scenarios in `specs` send two concurrent additions and expect one 409 or 422.

## Where it comes from

Jimmy Bogard, ["Dealing with optimistic concurrency control collisions"](https://www.jimmybogard.com/dealing-with-optimistic-concurrency-control-collisions/). Anton Martyniuk, ["Optimistic vs pessimistic concurrency in .NET"](https://antondevtips.com/blog/optimistic-vs-pessimistic-concurrency-in-dot-net).

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md).
