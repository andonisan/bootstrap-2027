---
id: complexity-towards-seven
title: "Complexity: the gate drops from 15 to 10, and the methods over 7 only go down"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [complexity, health]
scope: [scripts/check-complexity.mjs, health-baseline.json]
modules: []
tags: [quality]
---

# Complexity: the gate drops from 15 to 10, and the methods over 7 only go down

## Context

The `complexity` step failed on a method with a cyclomatic complexity above 15. Mark Seemann, in *Code That Fits in Your Head*, takes seven as the number of things a reader keeps in mind at once, and keeps each method's cyclomatic complexity at seven or less. The complexity here is what coverlet reports in the merged Cobertura file, counted from the IL: a `?.`, a `??`, each part of a pattern and each arm of a switch expression is a branch A method reads simpler than its number.

Measured on 2026-12-06, over 542 methods: 21 above 7, 5 above 10 (14, 14, 12, 12, 12), none above 15. The 21 include switch expressions with one arm per case, such as `TodosIntegrationEvents.From`, whose shape the model extractor reads (`new Contract(...)` in each arm), and value objects whose factories validate several fields. A gate at 7 would rewrite 21 methods at once, and the extractor depends on the switch arms of several of them.

## Decision

- **The gate is 10.** `CC_MAX` in `scripts/check-complexity.mjs` is 10. The methods above it were split, each into named parts, without new behaviour: `IdempotencyFilter.InvokeAsync` (the key's check and the claim in a transaction), `UseCaseTelemetry.Outcome` (the label of an error), `FeatureFlagCatalog.Refusal` (one refusal per rule), `OutboxMessage.From` (the ordering key and the trace context) and `Recipient.FromAssignee` (the mailbox check). After it, 552 methods, none above 10.
- **The target of 7, as a floor.** `scripts/health.mjs` measures `complexity.over-target`, the methods above 7, and `health-baseline.json` sets its ceiling at 21, today's count. Like every floor, it only goes down: a change that adds a method over 7 fails `health`, and one that splits one can lower the ceiling with `--raise`. When it reaches 0, the gate itself moves to 7.

## Consequences

- A method over 10 fails the build, which leaves 3 fewer branches of room than before.
- The switch expressions that map one case per arm stay as they are until a change touches them. Splitting one of the mappings the model extractor reads needs the extractor to read the new structure, and `model` fails until it does.
- The web keeps Biome's cognitive-complexity limit of 15 and the API Sonar's S3776 at 15. They count differently from coverlet, and this decision leaves them as they were.
