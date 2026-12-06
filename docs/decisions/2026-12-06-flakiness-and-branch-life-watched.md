---
id: flakiness-and-branch-life-watched
title: "Flakiness and the life of branches, measured and watched before they are gated"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [health, loop-test]
scope: [scripts/health/pipeline.mjs, scripts/health.mjs, health-baseline.json]
modules: []
tags: [ci, quality]
---

# Flakiness and the life of branches, measured and watched before they are gated

## Context

On 2026-12-06 three of the last 31 runs on `main` passed only when rerun: the `model` extractor and two e2e tests failed on a saturated runner, and the fixes are in [one model from the code](2026-12-05-one-model-from-the-code.md) and [e2e with Playwright Test](2026-12-05-e2e-with-playwright-test.md). A rerun that turns red into green hides the failure from every DORA signal, which only reads the final conclusion. Google's [Software Engineering at Google, chapter 11](https://abseil.io/resources/swe-book/html/ch11.html), treats flakiness as a cost to measure and keep low, not one to retry away. DORA's [trunk-based development](https://dora.dev/capabilities/trunk-based-development/) asks for fewer than three active branches, each living less than a day. The health board showed the lead time and nothing about branches.

## Decision

- `scripts/health/pipeline.mjs` adds three report-only groups to the health board, in a "Pipeline" section:
  - `flaky.reruns`: the share of the last 50 completed runs of `ci.yml` on `main` with `run_attempt` above one, and `flaky.passed-on-retry`, how many of them ended green, with their ids. Both come from the GitHub Actions runs `scripts/health.mjs` already reads.
  - `branches.active`: the branches of `origin` with commits that are not on `main`, each with its age. `branches.median-life`: the median, in hours, of the life of the branches merged into `main` in the last 90 days (merge time minus the first commit of the branch) and of the open ones (now minus their first commit), next to the count of commits pushed straight to `main`.
  - `stage.commit-minutes`, the ceiling of [the commit stage](2026-12-06-ci-in-two-stages.md), until its first runs are measured.
- `health-baseline.json` lists them as report-only, each with its reason. No step retries a failed command inside itself, so a rerun of the job is the only retry, and these signals count it.

## Consequences

- A rerun is visible on the board with its run id, and the share moves when a flaky step comes back.
- A floor for `flaky.*` is a later decision, once a quarter of runs shows what a normal share is. Lowering it then only tightens.
- `branches.*` reads what the checkout has: CI checks out the whole history and every branch of `origin`. A branch deleted after a squash merge doesn't leave a trace, and counts as a commit pushed to `main`.
