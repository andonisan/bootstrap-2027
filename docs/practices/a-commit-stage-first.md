---
id: a-commit-stage-first
title: "A commit stage first, of small tests, under a ceiling"
decisions: [ci-in-two-stages]
rules: []
steps: [test-unit-small, health]
---

# A commit stage first, of small tests, under a ceiling

## Essence

CI runs the build, the small tests and the lints first, in a few minutes, and the slow acceptance stage only when they pass. Each test project declares its size, and the commit stage runs the small tests alone.

## The problem it solves here

One job ran 45 steps at once, and a broken Markdown link came back after the mutation runs, 13 to 18 minutes later. A test that needed PostgreSQL looked like any unit test, so nothing said which tests could run without containers.

## Sketch

```xml
<TestSize>small</TestSize>
```

```csharp
[Trait("Size", "medium")]
public sealed class OutboxProcessorTests : IClassFixture<TestDatabase>, IAsyncLifetime
```

The stages are in [`verify.mjs`](../../scripts/verify.mjs) and [`ci.yml`](../../.github/workflows/ci.yml).

## The cost

The acceptance job sets up the runner and builds again, a few minutes more on a green change. Each new test project needs a size, and each database test in `Bootstrap.UnitTests` needs its trait.

## The signal that it is missing

Feedback on a typo arrives with the e2e results. Nobody can run "the fast tests" without a database. The commit stage grows a minute at a time and nobody notices.

## When not to apply it

A repository whose whole suite runs in two or three minutes gains nothing from a second stage.

## What enforces it

- `test-unit-small` runs the small unit tests without a database, so a database test without `Size=medium` fails, and it fails on a test project without `<TestSize>`.
- `health` measures `stage.commit-minutes`, the commit stage on GitHub Actions, against its ceiling in `health-baseline.json`.

## Where it comes from

Jez Humble and David Farley, *Continuous Delivery*, and DORA's ["Continuous integration"](https://dora.dev/capabilities/continuous-integration/). Test sizes from Titus Winters, Tom Manshreck and Hyrum Wright (eds.), [*Software Engineering at Google*, chapter 11](https://abseil.io/resources/swe-book/html/ch11.html).

## Decision

[CI in two stages: a commit stage of small checks with a ceiling, then the acceptance stage](../decisions/2026-12-06-ci-in-two-stages.md).
