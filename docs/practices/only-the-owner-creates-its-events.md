---
id: only-the-owner-creates-its-events
title: "Only the module that declares an event creates it"
decisions: [boot003-integration-event-ownership]
rules: [BOOT003]
steps: [api-build, test-analyzers]
---

# Only the module that declares an event creates it

## Essence

An integration event is declared in a module's Contracts project, and only that module creates one. Other modules receive it from the outbox.

## The problem it solves here

A Contracts project is public by design. Notifications references `Bootstrap.Modules.Todos.Contracts`, so it could call `new Completion(...)` and write it to an outbox of its own. It would then speak for Todos, and the architecture tests could not see it, because the reference itself is allowed.

## Sketch

```csharp
// In Bootstrap.Modules.Notifications: BOOT003
var forged = new Completion(listId, itemId, ...);
```

The rule is [`IntegrationEventOwnershipAnalyzer.cs`](../../src/Bootstrap.Analyzers/IntegrationEventOwnershipAnalyzer.cs). It works on assembly names, so a new module that follows the naming is covered without configuration.

## The cost

Test code has to be exempt to deliver events by hand, which `.editorconfig` marks with `bootstrap_test_code = true`.

## The signal that it is missing

An event type created in two modules. A consumer that republishes a modified copy of the event it received.

## When not to apply it

When events are a shared vocabulary that several producers emit by design, ownership moves to a schema registry or a contract per producer.

## What enforces it

BOOT003, an error in `api-build`, with its tests in `test-analyzers` (`IntegrationEventOwnershipTests`), which compile a Contracts assembly and a consumer under real assembly names.

## Where it comes from

This repository's own rule, promised in milestone 1. Derek Comartin, ["Domain events are not your public API"](https://codeopinion.com/domain-events-are-not-your-public-api/), on keeping integration events as a contract their owner publishes.

## Decision

[BOOT003: only the module that declares an integration event creates it](../decisions/2026-12-05-boot003-integration-event-ownership.md).
