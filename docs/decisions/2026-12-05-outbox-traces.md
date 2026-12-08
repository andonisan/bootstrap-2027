---
id: outbox-traces
title: "The outbox traces real work only, and continues the trace that raised the event"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-unit, test-functional, mutation-api]
scope: ["src/Bootstrap.BuildingBlocks/Messaging/**", "src/Modules/Notifications/Bootstrap.Modules.Notifications/Telemetry/**", src/Modules/Notifications/Bootstrap.Modules.Notifications/Mail/SmtpMailSender.cs, "src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/Migrations/**", observability/telemetry-catalog.json]
modules: [Todos, Notifications]
tags: [messaging, observability]
---

# The outbox traces real work only, and continues the trace that raised the event

## Context

The outbox dispatcher reads the Todos outbox once a second. The database client's instrumentation that the Aspire integration adds turned each read into a root trace, `api: SELECT todos.OutboxMessages`, whether or not anything was due. With `Observability__Grafana=true aspire start --isolated` and no traffic, `aspire otel traces` listed 22 traces after 20 seconds: 21 outbox polls and the Notifications retention's look at its inbox. A person looking for a request's trace had to scroll past them. When a message did go out, its publish, the handler's SQL and the mail were root traces too, cut off from the request that raised the event.

## Decision

- **A poll doesn't emit a span.** `OutboxProcessor` reads the due messages inside OpenTelemetry's `SuppressInstrumentationScope` (`MessagingTelemetry.UnobservedAsync`), so the database client's and EF Core's spans of the read are dropped by the SDK's sampler. The retention worker reads the rows it is about to delete the same way. Its deletes are traced as before.
- **A published message has its own span.** For each message in a batch, `MessagingTelemetry.StartProcess` starts a `Consumer` span named `process {EventType}` (`process Completion`), following the OpenTelemetry messaging conventions: `messaging.system` is `bootstrap.outbox`, `messaging.operation.type` and `messaging.operation.name` are `process`, `messaging.destination.name` is the event's full type name, `messaging.message.id` is its id, and `bootstrap.outbox.attempt` counts the attempt. The handlers, their SQL and the save of the attempt run under it. A failed attempt sets the span's status to error with `error.type` and the exception. The source is `Bootstrap.BuildingBlocks`, named after its assembly like the domain-rules meter. The service defaults already listen to it.
- **The message stores its trace context.** `OutboxMessage.From` stores the W3C `traceparent` and `tracestate` of `Activity.Current` in two new columns, `TraceParent` (`varchar(55)`) and `TraceState` (`varchar(512)`, the length W3C Trace Context asks vendors to keep, and a longer one is dropped). The migration `AddOutboxTraceContext` added them to `todos.OutboxMessages`. Today they are part of `InitialTodos` ([the move to PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md)). Notifications has no outbox, so it has no such columns.
- **The stored context is the parent.** The process span's parent is the stored context, marked remote. The OpenTelemetry conventions allow a parent or a link. A link would leave the dispatch in a trace of its own, and the Aspire dashboard lists links beside a span instead of drawing them in its tree. With a parent, the request, the dispatch, the handler's SQL and the mail read as one tree in one trace. A retry minutes later adds a span to an old trace, and that trace's duration grows with it. The attempt tag tells the attempts apart. A broker between processes, if one is ever added (see [the outbox](2026-12-05-outbox-in-process.md)), would put the same context in its message headers.
- **The mail has a span.** `SmtpMailSender` starts a `Client` span `notifications.mail.send` with `server.address` and `server.port`, never the recipient, from the module's `Bootstrap.Modules.Notifications` source.
- **Tested both ways.** Unit tests (`MessagingTelemetryTests`) check the stored context, its limits, the span's parent, kind, tags and error status, and that the poll's reads run suppressed while the handler does not. `TelemetryTests` in the Todos functional tests checks against PostgreSQL that three idle polls don't export a root span, and that completing an item assigned to `ines` yields the request span, `process Completion` under `todos.item.complete` in the same trace, and `notifications.mail.send` and the handler's SQL under it. `process Assignment`, `process Completion` and `notifications.mail.send` are in `observability/telemetry-catalog.json`.

## Consequences

- With no traffic, the dashboard doesn't show any trace. After a list, an assigned item and its completion, it shows three traces, and the item's two traces each end in their mail.
- BuildingBlocks references the `OpenTelemetry` package (1.21.0, the version the service defaults already bring) for `SuppressInstrumentationScope`.
- A message written before the migration has no context, and its dispatch starts a trace of its own.
- The dispatcher and the retention worker turn a failure while the host stops into an `OperationCanceledException`. The database client can cut off a save with its own exception when the host stops, and the host reports anything but a cancellation as a crash. A full `aspire do ci` showed it once, in the Notifications functional tests' teardown.
- A poll that fails, with the database down, still logs its error. Its span no longer shows, and the log record is how it is seen.
