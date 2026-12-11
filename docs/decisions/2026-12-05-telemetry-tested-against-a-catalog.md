---
id: telemetry-tested-against-a-catalog
title: "Telemetry is tested against a catalog"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-functional, api-build, test-analyzers]
scope: [observability/telemetry-catalog.json, tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs, "src/Bootstrap.ServiceDefaults/**", "src/Modules/*/Bootstrap.Modules.*/Telemetry/**"]
modules: []
tags: [observability, tests]
---

# Telemetry is tested against a catalog

## Context

The API's telemetry can break while every test passes. If the OpenTelemetry pipeline doesn't listen to a source or a meter, that source or meter is lost without an error. A metric renamed in code leaves a dashboard panel empty and an alert mute. A counter that appears with its first increment hides that increment from `rate()`. A counter recorded before the save, or on a request that didn't change anything, counts work that didn't happen.

## Decision

- **One catalog.** `observability/telemetry-catalog.json` lists the metrics (name, type, unit, labels) and the spans the API promises. It is the contract between the code and everything that reads its telemetry, today the Aspire dashboard. Labels use the attribute names that OpenTelemetry exports, such as `http.response.status_code`.
- **Tests read what the pipeline exports.** The functional tests add OpenTelemetry's in-memory exporters (`OpenTelemetry.Exporter.InMemory`, and a small log exporter that copies each record) to the pipeline the service defaults build. They don't listen to the `Meter` or the `ActivitySource` directly. A missing `AddMeter` or `AddSource` makes them fail. `TelemetryTests` checks that:
  - completing an item emits the `todos.item.complete` span with the list and item ids, under the request's server span;
  - completing an item twice counts it once and records its time to complete once;
  - reopening counts only an item that was done, and its log record has the request's trace id;
  - a broken domain rule is counted by its rule and logged in the request's trace;
  - every metric and span in the catalog is emitted, each metric has the catalog's type and unit and only the labels it declares, and no entry appears twice.
- **Names.** A module or building block calls its `ActivitySource` and `Meter` after its assembly (`Bootstrap.Modules.Todos`, `Bootstrap.BuildingBlocks`). The service defaults listen to `Bootstrap.*`. A new module doesn't have to change them.
- **The server side doesn't need an instrumentation package.** ASP.NET Core 11 emits its server spans, with `http.route` and the other semantic conventions, and its metrics itself, under `Microsoft.AspNetCore`. `ProbeFilter` marks the spans of `/health` and `/alive` as not recorded when they start, because ASP.NET Core sets `url.path` at that moment. No probe span, or span under it, is exported.
- **Counting rules.** The Todos counters start at zero. A metric is recorded after `SaveChangesAsync`, and on a state change only. Completing an item that is already done doesn't count. Labels take values from code, never from a request: `bootstrap.domain_rules.broken` has a `rule` label whose values are the rule ids in the domain.
- **BOOT006 and CQS014 keep the values bounded.** BOOT006 fails the build on a label of `Counter.Add` or `Histogram.Record` whose value does not come from the code: a constant, an enum, a static readonly field, a local assigned only those, a method of the same type that only returns them, or the `Text` of a `RuleCode`. So the use case and its outcome pass as they are. An `Error.Rule` holds a `RuleCode`, and CQS017 lets one be created only in a static readonly field from a constant, so the broken rule is counted from its `RuleCode` where the use case ends, with no `SuppressMessage`. CQS014 fails it on a `[SpanTag]` property that is not an enum, a `Guid` or a typed id (a value object named `*Id` or `*Key`), because the decorator tags the span before the validation runs. So `ChangeFlag` tags the flag key only once it parses as a `FlagKey`.
- **The telemetry tests run alone** (an xUnit collection with parallelization off). The change in a counter between two flushes is then the test's own.

## Consequences

- A new metric or span goes in the catalog, or the catalog test fails. The catalog test is its only check, since dashboards and alerts are gone ([why](2026-12-05-aspire-dashboard-is-enough.md)).
- `MeterProvider.ForceFlush()` returns `false` in the tests even when every metric arrives. The tests assert on what arrived instead.
- OpenTelemetry reuses a `LogRecord` after export, so the in-memory exporter of the tests copies each record out.
- `bootstrap.todos.items.time_to_complete` has buckets from a minute to a month. An item is done in minutes or in weeks, never in milliseconds.
- The broken-rule counter doesn't start at zero. The rule ids are spread through the domain, and a second list of them would drift. The first refusal of each rule is invisible to `increase()`.
