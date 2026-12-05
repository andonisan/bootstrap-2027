---
id: context-map-declared-in-code
title: "The context map's patterns are declared in the downstream module and checked against its references"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-architecture]
scope: [src/Bootstrap.BuildingBlocks/Modules/ContextRelationshipAttribute.cs, src/Modules/Notifications/Bootstrap.Modules.Notifications/ContextMap.cs, tests/Bootstrap.ArchitectureTests/ContextMapTests.cs]
modules: [Todos, Notifications]
tags: [architecture, ddd, modules]
---

# The context map's patterns are declared in the downstream module and checked against its references

## Context

The code says which module references which Contracts project: Notifications references `Bootstrap.Modules.Todos.Contracts`. It doesn't say how Notifications treats what it reads. A context map needs that pattern (conformist, anti-corruption layer, customer and supplier), and a pattern written only in a diagram drifts from the code the first time someone passes an event type into a domain class.

## Decision

- **The pattern is an assembly attribute in the downstream module.** `[assembly: ContextRelationship("Todos", RelationshipPattern.AntiCorruptionLayer)]`, in `Bootstrap.Modules.Notifications/ContextMap.cs`. The attribute and the enum live in `Bootstrap.BuildingBlocks.Modules`. Since a Contracts project is the upstream's Published Language by construction, the upstream module doesn't declare anything.
- **`ContextMapTests` holds the declaration to the code.** A module that references another module's Contracts without declaring the relationship fails. So does a declaration with no reference behind it. A module that declares `AntiCorruptionLayer` or `CustomerSupplier` may use the upstream's types only in its `Handlers` namespace and in its module class, where handlers are registered. A conformist module may use them anywhere.
- **What is true today.** Notifications is an anti-corruption layer towards Todos. `NotifyAssignee` reads `TodoItemAssigned` and `TodoItemCompleted` and hands `Notification.ItemAssigned` and `Notification.ItemCompleted` strings and dates. The test checks that the Notifications types using Todos' Contracts are only `NotifyAssignee` and `NotificationsModule`.
- **The rules are a pure function** (`ContextMap.Contradictions`), tested with made-up facts for each way a declaration can be wrong, apart from the test that reads the real assemblies.
- **The extractor reads the attribute** into `docs/model/model.json`, and `scripts/model.mjs` draws it in `docs/model/context-map.mmd` and the LikeC4 model (see [the model](2026-12-05-one-model-from-the-code.md)).

## Consequences

- A new consuming module has to say what it is towards its upstream before the architecture tests pass.
- Partnership and shared kernel are not in the enum: modules share only Contracts, never a model, so neither can happen here without breaking the module rules first.
