---
id: telemetry-against-a-catalog
title: "Telemetry is tested against a catalog"
decisions: [telemetry-tested-against-a-catalog, aspire-dashboard-is-enough, observability-ideas-from-estimations]
rules: [CQS014, BOOT006, CQS017]
steps: [api-build, test-analyzers, test-functional, test-unit]
---

# Telemetry is tested against a catalog

## Essence

A file lists the metrics and spans the API promises, with their type, unit and labels. Tests read what the OpenTelemetry pipeline exports and compare it with that file.

## The problem it solves here

Telemetry breaks while each test passes. A `Meter` that the pipeline never listens to is lost without an error, and a renamed metric leaves whoever reads it with an empty chart. Here `TelemetryTests` adds the in-memory exporters to the pipeline the service defaults build, and fails when an entry of the catalog is missing, has another type or unit, has an undeclared label, or appears twice.

## Sketch

```json
{ "name": "bootstrap.use_case.duration", "type": "histogram", "unit": "s", "labels": ["use_case", "outcome"] }
```

The catalog is [`telemetry-catalog.json`](../../observability/telemetry-catalog.json), and the tests are [`TelemetryTests.cs`](../../tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs).

## The cost

A new metric or span is a line in the catalog, or the build fails. The telemetry tests run alone, with parallelization off, and are slower for it.

## The signal that it is missing

Charts that went flat after a rename. Labels with a user's text in them, and a time series per user. A metric counted before the save it measures.

## When not to apply it

For a short-lived spike or a debugging span that nobody reads after the fix. The catalog is for what someone relies on.

## What enforces it

- `TelemetryTests` in `test-functional`: each catalog entry is emitted with its type, unit and only its labels. The counters start at zero and count once, after the save.
- `MessagingTelemetryTests` in `test-unit` for the outbox's spans.
- CQS014 fails `api-build` on a `[SpanTag]` property that is not an enum, a `Guid` or a typed id (a value object named `*Id` or `*Key`). The telemetry decorator tags the span before the validation runs, so a string there would hold whatever the user typed.
- BOOT006 fails `api-build` on a label of `Counter.Add` or `Histogram.Record` whose value does not come from the code: a constant, an enum, a static readonly field, a local assigned only those, a method of the same type that only returns them, or the `Text` of a `RuleCode`, and BOOT006 reports any other parameter or property. CQS017 fails it on a `RuleCode` created anywhere but in the initializer of a static readonly field, from a constant: each module declares its rules in the `Rules` class of its errors, so the `rule` label of `bootstrap.domain_rules.broken` takes one of a list the code declares, with no `SuppressMessage`. Both rules have their tests in `TelemetryValuesTests`, in `test-analyzers`.

## Where it comes from

Hugo Biarge's [Estimations](https://github.com/hbiarge/Estimations) and its [pull request 55](https://github.com/hbiarge/Estimations/pull/55): telemetry tests, counters that start at zero, bounded labels.

## Decision

[Telemetry is tested against a catalog](../decisions/2026-12-05-telemetry-tested-against-a-catalog.md), [no deployment, so the Aspire dashboard is enough](../decisions/2026-12-05-aspire-dashboard-is-enough.md) and [observability ideas taken from Estimations](../decisions/2026-12-05-observability-ideas-from-estimations.md).
