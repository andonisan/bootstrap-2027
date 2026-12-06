---
id: cross-cutting-in-decorators
title: "Cross-cutting work in decorators"
decisions: [use-cases-behind-decorators]
rules: [CQS004, CQS007]
steps: [api-build, test-analyzers, test-unit, test-functional]
---

# Cross-cutting work in decorators

## Essence

The work that each use case needs the same way, its span, its duration and its validation, sits in decorators in front of the handler. The endpoint injects its own handler and nothing else, and the handler contains only the use case.

## The problem it solves here

Each endpoint opened its own span and counted its own metrics by hand, and a new endpoint could forget both. Now `AddUseCases` registers each handler behind a telemetry decorator and, for a command, a validation one. An endpoint that took the `DbContext` directly would skip both, and the build refuses it.

## Sketch

```text
endpoint -> CommandTelemetry (span, duration, outcome) -> CommandValidation -> Handler
```

The decorators are in [`Decorators.cs`](../../src/Bootstrap.BuildingBlocks/UseCases/Decorators.cs), and their registration in [`UseCaseExtensions.cs`](../../src/Bootstrap.BuildingBlocks/UseCases/UseCaseExtensions.cs). They are keyed services, so `ValidateOnBuild` checks the whole chain at startup. There is no `ISender` and no MediatR. The endpoint's parameters state the one handler it calls.

## The cost

The chain is invisible in the handler's code, and a reader has to know the decorators exist. The registration is code of this repository to maintain, in place of a package.

## The signal that it is missing

The same five lines of logging, timing or validation at the start of each handler. An endpoint without a span because someone forgot it.

## When not to apply it

For work that only one use case needs, put it in its handler. A decorator for one case adds indirection and saves nothing.

## What enforces it

- CQS004: an endpoint that takes anything but route values, its request, a `CancellationToken` and its own handler. CQS007: a handler that opens a span, uses a `Meter` or calls a `*Telemetry` class. Both are errors in `api-build`, tested in `test-analyzers`.
- `UseCaseTests` in `test-unit` checks the span, its tags, the duration and its outcome for each kind of error. `UseCaseTests` in `test-functional` checks that each endpoint gets the telemetry decorator, then the validation one for a command, then the handler.

## Where it comes from

Milan Jovanović, ["CQRS pattern the way it should have been from the start"](https://www.milanjovanovic.tech/blog/cqrs-pattern-the-way-it-should-have-been-from-the-start): handlers injected in the endpoint, decorators applied at registration.

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md).
