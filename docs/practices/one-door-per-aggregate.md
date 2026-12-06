---
id: one-door-per-aggregate
title: "One door per aggregate"
decisions: [results-and-a-domain-without-primitives]
rules: [DDD002]
steps: [api-build, test-analyzers, test-unit]
---

# One door per aggregate

## Essence

A child entity changes only through a method of its aggregate root. The root is the one place that checks the invariants that span the root and its children.

## The problem it solves here

Any endpoint could change an `Item` without loading its `TodoList`. The list holds at most 200 items. The list counts them while it adds one, and an item alone cannot see the count. Now `Item` derives `Entity`, its changes are `internal`, and `TodoList.CompleteItem`, `ReopenItem`, `AssignItem` and `SetItemDueDate` are how a handler changes an item. Each returns `NotFound` when the item is not in the list.

## Sketch

```csharp
internal sealed class TodoList : AggregateRoot
{
    public Result<Item> CompleteItem(ItemId itemId, CompletedAt at) => Change(itemId, item => item.Complete(at));
}
```

The root is [`TodoList.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/TodoList.cs), and the child is [`Item.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Item.cs).

## The cost

A change to one item loads the whole list. A list with many items is a large load, and two people who edit different items of one list collide on the same row (see [optimistic concurrency per aggregate](optimistic-concurrency-per-aggregate.md)).

## The signal that it is missing

A handler that loads a child entity by its own id and changes it. A public setter or a public void method on an entity that is not a root. An invariant that a comment says to remember, such as "check the count before adding".

## When not to apply it

When no invariant spans the parent and its children. `Item` becomes an aggregate of its own when a rule about one item does not need the list, when a list grows past what one load holds, or when people who edit one list get 409s often. Then an item references its list by `ListId` only.

## What enforces it

- DDD002, an error in `api-build`: a call to a non-public method of a child entity from outside its namespace, and a public method of a child entity that returns nothing. Its tests run in `test-analyzers` (`DomainRulesTests`).
- The domain's unit tests in `test-unit` go through the root.

## Where it comes from

Vaughn Vernon, ["Effective Aggregate Design, part I"](https://www.dddcommunity.org/wp-content/uploads/files/pdf_articles/Vernon_2011_1.pdf): small aggregates around a real invariant. Martin Fowler on [the DDD aggregate](https://martinfowler.com/bliki/DDD_Aggregate.html), after Eric Evans.

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md).
