---
id: mutation-testing
title: "Mutation testing on every change"
decisions: [mutation-testing-in-ci]
rules: []
steps: [mutation-api, mutation-web, health]
---

# Mutation testing on every change

## Essence

Stryker changes the code, one small mutation at a time, and checks that a test fails for each one. It runs in `aspire do ci`, on every change, with a break threshold that only goes up.

## The problem it solves here

Coverage says a line ran. It does not say a test would fail if the line were wrong. The web's score, 65 at first, showed UI components whose mutants no test noticed, at a coverage above 98%. The API's domain, the outbox, Notifications and Flags are at 100.

## Sketch

```text
mutation-api: Stryker.NET on Todos, the outbox, Notifications and Flags (break at 95)
mutation-web: StrykerJS on apps/web (break just under the measured score)
```

The configurations are [`stryker-config.json`](../../tests/Bootstrap.UnitTests/stryker-config.json), [`stryker-messaging.json`](../../tests/Bootstrap.UnitTests/stryker-messaging.json), [`stryker-notifications.json`](../../tests/Bootstrap.UnitTests/stryker-notifications.json), [`stryker-flags.json`](../../tests/Bootstrap.UnitTests/stryker-flags.json) and [`stryker.config.json`](../../apps/web/stryker.config.json).

## The cost

Time: on GitHub's 2-vCPU runner `mutation-web` takes about 8 minutes and is the end of the longest path of the pipeline. Stryker.NET builds in a configuration of its own, `Mutation`, to stay out of the other steps' way. The web's score moves a little between runs, and its floor has a noise of 2 points.

## The signal that it is missing

Tests with no assertion, or that assert only that nothing threw. High coverage next to bugs in the covered lines.

## When not to apply it

On code whose tests are slow, such as the Gherkin scenarios, mutation multiplies the time. Stryker.NET mutates with the unit tests only.

## What enforces it

- `mutation-api` and `mutation-web` fail under their break thresholds.
- `health` compares each score with its floor in `health-baseline.json`, which only rises.

## Where it comes from

This repository's own practice, carried over from the earlier bootstrap. The rankings of readings it was built on have no source on mutation testing.

## Decision

[Mutation testing runs in `ci`, as two steps](../decisions/2026-12-05-mutation-testing-in-ci.md).
