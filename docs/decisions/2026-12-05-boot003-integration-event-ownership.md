---
id: boot003-integration-event-ownership
title: "BOOT003: only the module that declares an integration event creates it"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-analyzers, api-build]
scope: ["src/Bootstrap.Analyzers/**", "src/Modules/*/Bootstrap.Modules.*.Contracts/**", ".editorconfig"]
modules: []
tags: [analyzers, messaging]
---

# BOOT003: only the module that declares an integration event creates it

## Context

Milestone 1 promised BOOT003 for when modules publish events. A Contracts project is public by design, so any module that references it can call `new TodoItemCompleted(...)` and write it to its own outbox. That module would then speak for Todos, and the architecture tests cannot see it, because the reference itself is allowed.

## Decision

- An integration event is a non-abstract type that inherits `Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent`.
- It is declared in an assembly named `Bootstrap.Modules.<Name>.Contracts`. A declaration anywhere else is BOOT003.
- Only `Bootstrap.Modules.<Name>` and its Contracts assembly may create one, with `new` (explicit or target-typed) or a `with` expression, which makes a new event from an old one. Any other assembly that does is BOOT003. Receiving an event, passing it on or calling a factory in the Contracts project is allowed.
- Test code may create and declare events, to deliver them by hand. `.editorconfig` marks `tests/**.cs` with `bootstrap_test_code = true`, as BOOT001 does with the composition root.
- `tests/Bootstrap.Analyzers.Tests/IntegrationEventOwnershipTests.cs` compiles a Contracts assembly and a consumer under real assembly names and checks each case.

## Consequences

- The rule works on assembly names. A new module that follows the naming in ARCHITECTURE.md is covered without configuring anything.
- JSON deserialization in the dispatcher does not count as creating an event, which is how other modules receive it.
