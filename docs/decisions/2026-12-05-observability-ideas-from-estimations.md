---
id: observability-ideas-from-estimations
title: "Observability ideas taken from Estimations"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-functional]
scope: [observability/telemetry-catalog.json, "src/Modules/Todos/Bootstrap.Modules.Todos/Telemetry/**"]
modules: [Todos]
tags: [observability]
---

# Observability ideas taken from Estimations

## Context

Hugo Biarge's [Estimations](https://github.com/hbiarge/Estimations) is a .NET sample about observability, with OpenTelemetry, Aspire and Grafana. Its [pull request 55](https://github.com/hbiarge/Estimations/pull/55) adds a talk that walks through its practices. They include business metrics with bounded labels, counters that start at zero, recording once a message is handled, the trace context kept across callbacks, telemetry tests, and alerts on work that doesn't finish. Bootstrap is smaller. It is one process with a database.

## Decision

Taken:

- **Telemetry is code and has tests.** Estimations tests its metrics and spans with `MetricCollector` and `ActivityListener`. Here the tests read OpenTelemetry's in-memory exporters instead. They also catch the failure the talk warns about, a meter or source that the pipeline never listens to.
- **Counters start at zero**, because a rate over a series can't see the increment that created it.
- **Count once, after the work is done.** Estimations records when the bus acknowledges the message. Here a metric is recorded after the save, and only when the state changed.
- **Bounded labels.** Estimations maps unknown customers to `other`. Here the repository's own metrics take their label values from code (a rule id, a use case, an outcome), and the catalog test fails on a label the catalog doesn't declare.
- **Business metrics next to the request metrics.** They count lists created and items added, completed and reopened, and measure the time to complete an item.

Left:

- **Trace context across callbacks and message headers**, the signed `traceparent` and span links. Bootstrap has no callbacks yet. The outbox of milestone 2 is where the context will have to cross a boundary.
- **Alerts, saved dashboards, exemplars, and Tempo and Loki.** With no deployment, telemetry is read in the Aspire dashboard, and the alert on work that doesn't finish, taken at first, went with the rest of the stack ([why](2026-12-05-aspire-dashboard-is-enough.md)).
- **`peer.service`, an on-call copy of the dashboards, sampling of long traces, chaos switches.** They answer problems of a distributed system that Bootstrap doesn't have. Chaos is milestone 4.

## Consequences

- After the outbox is merged, its consumer should continue the publisher's trace. That needs its own test, in the style of the callback tests in Estimations.
