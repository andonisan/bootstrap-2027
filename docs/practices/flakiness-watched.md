---
id: flakiness-watched
title: "Flaky runs and long branches, counted on the board"
decisions: [flakiness-and-branch-life-watched]
rules: []
steps: [health, loop-test]
---

# Flaky runs and long branches, counted on the board

## Essence

The health board counts the runs on `main` that needed a rerun, and how long branches live before they reach `main`. Both are shown as report-only signals until there is enough history to set a ceiling.

## The problem it solves here

The DORA signals read a run's final conclusion, so a run that was red and turned green on a rerun looked like any green run. Three of 31 runs on 2026-12-06 were like that, and the causes were found only by reading their logs.

## Sketch

```text
REPORT flaky.reruns            9.68   3 of the last 31 runs had more than one attempt
REPORT branches.median-life    0.39   7 merged and 0 open branches; 114 commits pushed straight to main
```

The signals are in [`pipeline.mjs`](../../scripts/health/pipeline.mjs).

## The cost

A health run calls the GitHub API for the runs and the jobs, which needs `actions: read` in CI and `gh` on a laptop.

## The signal that it is missing

"Just rerun it" in a team's chat. A red build that nobody looks at because it is usually flaky. Branches that live for weeks while the lead time looks fine.

## When not to apply it

A repository without CI history, or one hosted where reruns are not recorded, has nothing to count.

## What enforces it

- `health` measures them on every run and shows them on the board, report-only, with the reasons in `health-baseline.json`.
- `loop-test` runs their tests in `scripts/health/health.test.mjs`.

## Where it comes from

Titus Winters, Tom Manshreck and Hyrum Wright (eds.), [*Software Engineering at Google*, chapter 11](https://abseil.io/resources/swe-book/html/ch11.html), on flaky tests. DORA, ["Trunk-based development"](https://dora.dev/capabilities/trunk-based-development/).

## Decision

[Flakiness and the life of branches, measured and watched before they are gated](../decisions/2026-12-06-flakiness-and-branch-life-watched.md).
