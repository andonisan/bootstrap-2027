---
id: context-map-in-code
title: "The context map is declared in code"
decisions: [context-map-declared-in-code]
rules: []
steps: [test-architecture, model]
---

# The context map is declared in code

## Essence

Each downstream module says in an assembly attribute how it treats its upstream: anti-corruption layer, customer and supplier, or conformist. Then a test compares that declaration with the code's references and types.

## The problem it solves here

The code said that Notifications references Todos' Contracts. It did not say how Notifications treats what it reads. A pattern written only in a diagram drifts the first time someone passes an event type into a domain class. Here Notifications declares an anti-corruption layer, and the test checks that only `NotifyAssignee` and the module class use Todos' types.

## Sketch

```csharp
[assembly: ContextRelationship("Todos", RelationshipPattern.AntiCorruptionLayer)]
```

The declaration is [`ContextMap.cs`](../../src/Modules/Notifications/Bootstrap.Modules.Notifications/ContextMap.cs). The model draws it in `docs/model/context-map.mmd`.

## The cost

A new consuming module has to say what it is towards its upstream before the architecture tests pass.

## The signal that it is missing

Upstream event types deep in a downstream domain. A context map in a wiki that nobody can check.

## When not to apply it

With one module, or modules that don't exchange anything, there is no map to draw.

## What enforces it

- `ContextMapTests` in `test-architecture`: a reference without a declaration, a declaration without a reference, and upstream types outside `Handlers` for an anti-corruption layer.
- `model` fails when the drawn map differs from the code.

## Where it comes from

Eric Evans, the [DDD Reference](https://www.domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf): Context Map and Anticorruption Layer.

## Decision

[The context map's patterns are declared in the downstream module and checked against its references](../decisions/2026-12-05-context-map-declared-in-code.md).
