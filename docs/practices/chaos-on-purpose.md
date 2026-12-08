---
id: chaos-on-purpose
title: "Failures are caused on purpose, and tested"
decisions: [chaos-from-the-dashboard, notifications-under-chaos]
rules: []
steps: [test-chaos, test-unit]
---

# Failures are caused on purpose, and tested

## Essence

The failures a developer worries about can be caused from the Aspire dashboard: a slow or failing API, PostgreSQL stopped or frozen, Mailpit paused. Tests cause the same failures against the real AppHost and check what the app does.

## The problem it solves here

Running the cases showed gaps that no other test saw. A request against a stopped database took 30 seconds and ended in a 500. With Mailpit paused, one send waited forever and every message behind it waited too. A message that could never be read was retried for eight minutes. Each gap got a fix and a test in `tests/Bootstrap.ChaosTests`, and a row in `docs/chaos.md`.

## Sketch

```csharp
api.WithChaosFaultCommands();                               // latency, errors, off: POST /_chaos/...
builder.AddPostgres("postgres").WithChaosPauseCommands();   // pause and resume the container
```

The commands are in [`Chaos.cs`](../../src/Bootstrap.AppHost/Chaos.cs), the API's switch in [`ChaosSwitch.cs`](../../src/Bootstrap.BuildingBlocks/Chaos/ChaosSwitch.cs), and the cases in [`docs/chaos.md`](../chaos.md).

## The cost

The chaos tests need a container runtime and take about two minutes, most of it starting and restarting PostgreSQL. The switch exists only in Development, so a mistake in the guard would expose `/_chaos`, and a unit test checks the five combinations of environment and setting.

## The signal that it is missing

Nobody knows what the app does when the database stops. A timeout that is the library's default. Incidents that are the first test of a failure mode.

## When not to apply it

Faults that happen at a rate, such as one request in a hundred, make tests probabilistic. Here a fault applies to each request while it is on.

## What enforces it

- `test-chaos` runs each case of `docs/chaos.md` against the AppHost, through the same commands the dashboard shows.
- `test-unit` checks that the switch is off outside Development, and the send timeout and poison message handling.

## Where it comes from

This repository's milestone 4, which asked for failures caused on purpose. Michael Nygard, [*Release It!*](https://pragprog.com/titles/mnee2/release-it-second-edition/), the stability patterns: timeouts, fail fast and steady state.

## Decision

[Chaos from the dashboard: Aspire commands and an own fault switch](../decisions/2026-12-05-chaos-from-the-dashboard.md), and [notifications under chaos](../decisions/2026-12-05-notifications-under-chaos.md).
