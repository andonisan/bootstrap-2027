---
id: the-checks-only-tighten
title: "The checks only tighten"
decisions: [health-and-dora-without-deployment, modes-trend-and-ai-share, tests-on-microsoft-testing-platform]
rules: []
steps: [health, api-coverage, loop-test]
---

# The checks only tighten

## Essence

Each signal of the project's health has a floor or a ceiling in `health-baseline.json`. Only `--raise` moves a floor, and never back. The build fails when the file is looser than in the last commit or in the base of the change. CI checks out a pull request as a merge commit that already contains the new baseline, so a comparison with `HEAD` alone would let a pull request lower a floor.

## The problem it solves here

A check says pass or fail, and none said whether the repository was getting better or worse: coverage could drop from 99.6% to 99.1% and the check still passed. Now `scripts/health.mjs` measures each signal from a real report, coverage measured with coverlet on Microsoft.Testing.Platform among them, and holds it to its floor. A practice meant to be stricter than it is, such as `module-coupling` in report mode, is written down in `expectedModes`, and the expectation cannot be lowered either.

## Sketch

```json
"coverage.api.Bootstrap.Modules.Todos": { "min": 99.58 },
"mutation.web": { "min": 69.49, "noise": 2 }
```

The floors are in [`health-baseline.json`](../../health-baseline.json), and the ratchet in [`ratchet.mjs`](../../scripts/health/ratchet.mjs).

## The cost

A deliberate drop, such as deleting a dead module's tests, cannot lower a floor in a commit. It is merged with the check red and a reason in the pull request, or the signal goes with its code. A signal that varies between runs needs a `noise` value, and widening it counts as loosening.

## The signal that it is missing

Thresholds lowered in the same commit that broke them. A coverage number nobody can compare with last month's.

## When not to apply it

For a signal that moves without a commit here, such as outdated packages or step durations, a floor would fail builds nobody broke. Those are report-only, each with its reason.

## What enforces it

- `health` fails when a signal is under its floor, when a floor has no signal, and when the baseline is looser than in `HEAD` or in the base of the change, the merge base with `origin/main`.
- `api-coverage` merges the coverage that coverlet writes and checks the fixed floors.
- `loop-test` runs the health script's tests, and those of [`base.mjs`](../../scripts/change/base.mjs), which reads each ratchet's file at `HEAD` and at the base of the change.

## Where it comes from

Nicole Forsgren, Jez Humble and Gene Kim, [the four keys of DORA](https://dora.dev/guides/dora-metrics-four-keys/), adapted to a repository without deployment.

## Decision

[Project health as code, and DORA adapted to a repository without deployment](../decisions/2026-12-05-health-and-dora-without-deployment.md), [checks with a declared mode, a trend per signal, and the AI share](../decisions/2026-12-05-modes-trend-and-ai-share.md), and [tests on Microsoft.Testing.Platform, with coverlet.MTP](../decisions/2026-12-05-tests-on-microsoft-testing-platform.md).
