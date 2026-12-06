---
id: no-primitives-in-the-domain
title: "A domain without primitives"
decisions: [results-and-a-domain-without-primitives]
rules: [DDD001]
steps: [api-build, test-analyzers, test-unit]
---

# A domain without primitives

## Essence

Entities, aggregates and domain events speak in their own types: typed ids, value objects and enums. A `string`, a `Guid` or a `bool` stays inside a value object, at the edges with JSON and SQL.

## The problem it solves here

The entities exposed `Guid`, `string`, `bool` and `DateTimeOffset`. A list id could be passed where an item id was meant, and the compiler said nothing. An entity took a title of any length without checking it. Today `ListId` and `ItemId` are different types, and a `Title` exists only after `Title.Create` has checked it.

## Sketch

```csharp
internal readonly record struct Title : IValueObject<Title, string>
{
    public static Result<Title> Create(string? value) => ...;   // the only way in, with the rule
}

public Result<Item> CompleteItem(ItemId itemId, CompletedAt at);  // no Guid, no DateTimeOffset
```

The value objects of Todos are in [`Texts.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Texts.cs), [`Moments.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Moments.cs) and [`Ids.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Ids.cs). EF Core stores each one as its primitive by convention, through [`IValueObject`](../../src/Bootstrap.BuildingBlocks/Domain/IValueObject.cs).

## The cost

More types: a new field on an entity means a value object or an enum. A value object needs a factory, a convention to store it, and sometimes a converter for a route. The contracts, the persistence and the endpoints still use primitives, and the mapping between both sides is code to write.

## The signal that it is missing

Parameters of the same primitive type side by side, such as `(Guid listId, Guid itemId)`. The same length check in an attribute, in a validator and in the entity. A `bool isDone` next to a `DateTimeOffset? completedAt` that can disagree with it.

## When not to apply it

Outside the domain: integration events, request and response records, EF Core configuration and SQL keep primitives, because there the domain meets JSON and SQL. A static helper class, a constant and an enum are exempt.

## What enforces it

- DDD001, an error in `api-build`: a non-private member of an entity, an aggregate or a domain event that uses a primitive, also inside a nullable, an array or a generic argument. Its tests run in `test-analyzers` (`DomainRulesTests`).
- A unit test per module DbContext, in `test-unit`, fails when a value object or a converter changes the schema without a migration (`HasPendingModelChanges`).

## Where it comes from

Mark Seemann, ["From Primitive Obsession to domain modelling"](https://blog.ploeh.dk/2015/01/19/from-primitive-obsession-to-domain-modelling/). Vladimir Khorikov, ["Functional C#: Primitive obsession"](https://enterprisecraftsmanship.com/posts/functional-c-primitive-obsession/). Andrew Lock's series on [strongly-typed ids in EF Core](https://andrewlock.net/strongly-typed-ids-in-ef-core-using-strongly-typed-entity-ids-to-avoid-primitive-obsession-part-4/).

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md).
