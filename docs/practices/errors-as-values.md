---
id: errors-as-values
title: "Errors as values"
decisions: [results-and-a-domain-without-primitives]
rules: [CQS008, CQS010, CQS011]
steps: [api-build, test-analyzers, test-functional, specs]
---

# Errors as values

## Essence

For a failure the business expects, a method returns `Result<T>`, which is either the value or an `Error`. Bugs and the infrastructure still throw.

## The problem it solves here

The domain threw `DomainRuleException` when a list was full, and a handler far away turned it into a 422. Nothing in the signature of `TodoList.AddItem` told its caller that a list can be full, so a new caller could forget it and answer a 500. Now `AddItem` returns `Result<Item>`, and the compiler makes every switch over it name the value, the error and `null`.

## Sketch

```csharp
public Result<Item> AddItem(ItemDraft draft, CreatedAt createdAt)
{
    if (_items.Count >= MaxItems)
        return TodosErrors.ListFull;   // Error.Rule("list.full"), a 422 at the edge
    ...
}
```

The union is [`Result.cs`](../../src/Bootstrap.BuildingBlocks/Results/Result.cs), the errors are a closed hierarchy in [`Error.cs`](../../src/Bootstrap.BuildingBlocks/Results/Error.cs), and [`ResultHttp.cs`](../../src/Bootstrap.BuildingBlocks/Http/ResultHttp.cs) is the one place that turns them into HTTP.

## The cost

Code reads longer: a handler chains `Then` and `ThenAsync` instead of letting an exception fly. Each error needs a code and a message. A Result never crosses the wire. Each endpoint calls `ToHttp` to translate it.

## The signal that it is missing

A `catch` in an endpoint that turns one exception type into a status code. An exception named after a business rule. A 500 in the logs for a request that only asked for something the rules forbid.

## When not to apply it

For a bug or for the infrastructure: the database down, seed data that breaks a rule, a `default(Result<T>)`. Those throw, and the exception handler answers 500. Also not for a command that is idempotent and cannot fail, such as completing an item that is already done: it returns the item as it is.

## What enforces it

- CQS008: a handler that throws. CQS010: a switch over a Result with a discard, `var` or `default` arm. CQS011: an endpoint that returns a Result instead of translating it. All three are errors in `api-build`, with their tests in `test-analyzers` (`ResultRulesTests`, `UseCaseRulesTests`).
- The 404, 409 and 422 an endpoint answers, in `test-functional` and in the scenarios of `specs`.

## Where it comes from

Oskar Dudycz, ["Should you throw, return a result, or neither?"](https://event-driven.io/en/throw-result-or-neither/), gives the three cases. Milan Jovanović, ["C# union types vs the Result pattern"](https://www.milanjovanovic.tech/blog/csharp-union-types-vs-result-pattern), warns of the 200 with the union serialized. That warning is the reason a Result never crosses the wire here.

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md).
