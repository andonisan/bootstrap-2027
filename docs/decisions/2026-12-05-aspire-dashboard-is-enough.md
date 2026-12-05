---
id: aspire-dashboard-is-enough
title: "No deployment, so the Aspire dashboard is enough"
status: accepted
date: 2026-12-05
supersedes: [grafana-stack-opt-in]
superseded-by: null
enforced-by: [test-unit, test-functional]
scope: ["observability/**", src/Bootstrap.AppHost/AppHost.cs, "src/Bootstrap.ServiceDefaults/**"]
modules: []
tags: [observability]
---

# No deployment, so the Aspire dashboard is enough

## Context

[The opt-in Grafana stack](2026-12-05-grafana-stack-opt-in.md) added an OpenTelemetry Collector, Prometheus with alert rules, and Grafana with two dashboards, all as files checked by promtool and `otelcol-contrib validate`. This repository will have no deployment, by the owner's choice. It runs on a laptop with `aspire start`, and in CI.

Without a deployment there is no environment to watch. Prometheus ran only while someone had turned the stack on, and forgot its data when it stopped. An alert rule protects nothing when no Prometheus is running to evaluate it, and there was no Alertmanager to tell anyone. The stack cost a pinned tool (promtool), three pinned images, a YAML parser and a check step, to guard files that nobody reads.

## Decision

- **The Aspire dashboard is the one place to read telemetry.** `aspire start` opens it with the traces, logs and metrics of every resource. `aspire otel traces` reads the same data from a terminal.
- **Removed.** `src/Bootstrap.AppHost/Observability.cs` and its call in `AppHost.cs`. The collector config, the Prometheus config, the alert rules and their tests, and the Grafana provisioning and dashboards in `observability/`. Promtool in `mise.toml`, the `yaml` dev dependency, `scripts/check-observability.mjs` and the `observability` step of `aspire do ci`.
- **Kept, each with its check:**
  - `observability/telemetry-catalog.json`, the metrics and spans the API promises. `TelemetryTests` in the Todos functional tests (step `test-functional`) fails when an entry isn't emitted, when a metric's type or unit differs from the catalog, when a metric has a label the catalog doesn't declare, or when an entry appears twice. The step's only remaining job beyond those tests was to read the catalog as Prometheus names, so the step went instead of shrinking.
  - The modules' `ActivitySource` and `Meter`, which the service defaults listen to by the `Bootstrap.*` prefix. `TelemetryTests` fails when the pipeline doesn't export them.
  - The trace context through the outbox, from the request to the mail ([outbox traces](2026-12-05-outbox-traces.md)). `MessagingTelemetryTests` (step `test-unit`) and `TelemetryTests` check it.
- **The catalog uses OpenTelemetry's names.** Labels are attribute names as exported, such as `http.response.status_code`, and the catalog has no resource labels.

## Consequences

- The catalog's metrics still start at zero and still have bounded labels. Those rules come from [the catalog decision](2026-12-05-telemetry-tested-against-a-catalog.md), not from the stack.
- The Aspire dashboard forgets the telemetry when the app stops. That is fine for a laptop and a CI run.
- A real deployment would bring dashboards and alerts back. They would come with a backend that runs all the time, an alert route that reaches a person, and a check in `aspire do ci` for the files, as the superseded decision did. Its text and the history in git are the starting point.
