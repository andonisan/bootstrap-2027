---
id: trace-through-the-outbox
title: "The trace crosses the outbox"
decisions: [outbox-traces]
rules: []
steps: [test-unit, test-functional, mutation-api]
---

# The trace crosses the outbox

## Essence

An outbox message stores the trace context of the request that raised it. The dispatch continues that trace, and a poll that finds nothing doesn't emit a span.

## The problem it solves here

Each poll of the outbox was a root trace, 21 of them in 20 seconds with no traffic, and a request's trace was lost among them. When a message went out, its handler and its mail were root traces too, cut off from the request. Now `OutboxMessage.From` stores the `traceparent`, the process span takes it as its parent, and the request, the dispatch and the mail read as one tree.

## Sketch

```text
todos.item.complete (request)
  process Completion (consumer, parent: the stored traceparent)
    notifications.mail.send
```

The context is stored in [`OutboxMessage.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/OutboxMessage.cs), and the spans are in [`MessagingTelemetry.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/MessagingTelemetry.cs).

## The cost

The outbox table needs two more columns and a migration. A retry minutes later adds a span to an old trace, and that trace's duration grows with it.

## The signal that it is missing

A dashboard full of polling queries. A mail whose trace starts at the dispatcher, with no way back to the request that caused it.

## When not to apply it

With a broker between processes, the same context goes in the message headers. A link in place of a parent fits fan-out, where one message starts many unrelated pieces of work.

## What enforces it

- `MessagingTelemetryTests` in `test-unit`: the stored context, its limits, the span's parent, kind and tags, and that a poll runs suppressed.
- `TelemetryTests` in `test-functional`: idle polls don't export a root span, and a completion yields one trace that ends in its mail.
- `mutation-api` mutates the outbox code with these tests.

## Where it comes from

This repository's own measurement: `aspire otel traces` listed 21 polls in 20 seconds. The idea of keeping the trace across a boundary is in Hugo Biarge's [Estimations](https://github.com/hbiarge/Estimations/pull/55), which this repository left for the outbox.

## Decision

[The outbox traces real work only, and continues the trace that raised the event](../decisions/2026-12-05-outbox-traces.md).
