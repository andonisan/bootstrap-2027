---
id: grafana-stack-opt-in
title: "Dashboards and alerts as code, in an opt-in Grafana stack"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: aspire-dashboard-is-enough
enforced-by: []
scope: ["observability/**"]
modules: []
tags: [observability]
---

# Dashboards and alerts as code, in an opt-in Grafana stack

Superseded by [no deployment, the Aspire dashboard is enough](2026-12-05-aspire-dashboard-is-enough.md). The stack, its files and its check were removed. The text below is the decision as it was.

## Context

The Aspire dashboard shows traces, logs and metrics while the app runs, and forgets them when it stops. It has no saved dashboards and no alerts. Dashboards and alerts made by hand in a UI drift from the code and are never reviewed.

## Decision

- **Files in `observability/`.** The Grafana dashboards are JSON files in `grafana/dashboards/`, with their provisioning in `grafana/provisioning/`. Prometheus has its config in `prometheus/prometheus.yml`, the alert rules in `prometheus/rules/*.rules.yml` and their tests in `*.rules.test.yml`. The collector config is `otel-collector/config.yaml`. Grafana loads the dashboards read-only (`allowUiUpdates: false`). A change to a dashboard is a change to its JSON.
- **Opt-in.** `src/Bootstrap.AppHost/Observability.cs` adds the stack only when `Observability:Grafana` is true (`Observability__Grafana=true aspire start`). Without it, `aspire start` and the end-to-end tests start what they started before, and the Aspire dashboard stays the default view.
- **One path for the telemetry.** With the stack on, the API sends OTLP to an OpenTelemetry Collector. The collector forwards everything to the Aspire dashboard and the metrics to the OTLP receiver of Prometheus. Prometheus doesn't scrape the API. Grafana reads Prometheus and shows the alerts next to the dashboards.
- **Pinned images, at least a week old.** `otel/opentelemetry-collector-contrib:0.166.0` was pushed on 2026-11-25, `prom/prometheus:v3.16.0` on 2026-11-05 and `grafana/grafana:13.3.2` on 2026-11-24. The tags live in `Observability.cs`, and the check reads them from there.
- **Every alert has two rule tests.** In one, a bad series triggers it. In the other, a good series doesn't. `promtool test rules` runs them.
- **A check for all of it.** `scripts/check-observability.mjs` parses every dashboard and rule. It fails on a query that uses a metric or label outside the [telemetry catalog](2026-12-05-telemetry-tested-against-a-catalog.md), a panel on a datasource that isn't provisioned, a repeated uid or panel id, or an alert without both tests. Then promtool checks the config, the rules and every dashboard query (as recording rules), and runs the rule tests. `otelcol-contrib validate` checks the collector config. Each tool runs as a CLI when it is on the path (`mise install` adds promtool 3.16.0), else in its pinned container, else the script skips it with the reason. This follows [the scanners' rule](2026-12-05-scanners-cli-or-container.md). With `CI` set, a skip fails.

## Consequences

- The Prometheus names come from the catalog by OpenTelemetry's rule. A dot becomes `_`, the unit `s` adds `_seconds`, a counter adds `_total` and a histogram has `_bucket`, `_count` and `_sum`. A push of OTLP to Prometheus 3.16.0 confirmed these names once, and showed that Prometheus sets `job` and `instance` from the service name and instance id.
- Prometheus forgets its data when the stack stops. The stack is for watching the app and its alerts during a run, not for history.
- The collector sends to the Aspire dashboard through the container host name, and the dashboard's development certificate is for `localhost`. The collector skips the certificate check for that one exporter. It is a development stack only.
- There is no Alertmanager. An alert shows as firing in Prometheus and Grafana, and nobody gets a notification.
