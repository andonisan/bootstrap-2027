---
id: metrics-from-domain-events
title: "Business metrics come from domain events"
decisions: [use-cases-behind-decorators]
rules: [CQS007]
steps: [api-build, test-functional]
---

# Business metrics come from domain events

## Essence

A business metric, such as items completed, is counted by a handler of the domain event, after the save went through. Handlers do not count.

## The problem it solves here

A handler that counted a completion before the save, or on a request that didn't change anything, counted work that did not happen. Now the domain raises `ItemCompleted`, the DbContext saves, and only then `TodosProbe` counts it. A completion of a done item raises nothing, and is not counted. The development seed's lists count too, as any other save does.

## Sketch

```csharp
internal sealed class TodosProbe(TodosTelemetry telemetry) : IDomainEventHandler<ListCreated>, ...
{
    public void Handle(ListCreated domainEvent) => telemetry.ListCreated();
}
```

The probe is [`TodosProbe.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Telemetry/TodosProbe.cs).

## The cost

A metric needs a domain event, and a domain event needs a reason to exist beyond the metric. The path from a request to a counter is one hop longer to follow.

## The signal that it is missing

`telemetry.Something()` calls in the middle of handlers. Counters that rise on failed requests.

## When not to apply it

For technical metrics, such as the duration of a use case, the decorator measures them. A domain event is for something the business would name.

## What enforces it

- CQS007, an error in `api-build`: a handler that uses a `Meter`, an `ActivitySource` or a `*Telemetry` class.
- `TelemetryTests` in `test-functional`: completing an item twice counts it once.

## Where it comes from

Pete Hodgson, ["Domain-Oriented Observability"](https://martinfowler.com/articles/domain-oriented-observability.html), the Domain Probe.

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md).
