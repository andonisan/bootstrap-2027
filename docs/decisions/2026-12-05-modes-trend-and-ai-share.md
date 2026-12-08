---
id: modes-trend-and-ai-share
title: "Checks with a declared mode, a trend per signal, and the AI share beside the checks"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [health, loop-test]
scope: [scripts/verify.mjs, scripts/health.mjs, "scripts/health/**", health-baseline.json, scripts/site.mjs, "scripts/site/**", ".github/workflows/ci.yml"]
modules: []
tags: [ci, quality]
---

# Checks with a declared mode, a trend per signal, and the AI share beside the checks

## Context

The health board says whether each signal is at its floor, and the landing page lists the steps of `aspire do ci`. Neither said the following.

- How strictly a practice holds. Most steps fail the build, `module-coupling` only prints, coverage holds to a floor, and the DORA keys are only reported. The board did not say which is which, nor which practice is meant to become stricter. A practice in place but in a looser mode than intended looked the same as one that is done.
- Where a number is going. The board shows one run. Without a database, nobody can see whether a floor rose or a measurement drifts towards it.
- Who wrote the changes. Every commit on `main` so far has a `Co-Authored-By:` trailer naming an AI assistant. The site says so in the open, beside the checks that every change runs.

## Decision

### Modes

- A practice holds in one of three modes: `blocking` (a failure fails the build), `threshold` (a number held to a floor or a ceiling of `health-baseline.json`) or `report` (measured, never fails).
- Each mode is declared once, where the practice is defined. A step of `scripts/verify.mjs` is `blocking` unless it says `mode: 'report'`, as `module-coupling` and `glossary` do. `verify.mjs --list` prints the mode. A signal's mode follows from the baseline: a floor makes it a threshold, a `reportOnly` entry makes it a report.
- `expectedModes` in `health-baseline.json` names the practices meant to be stricter than they are, each with its mode and why: a signal id or `prefix.*`, or `step:<id>` for a step. When this was decided they were `dora.*` (threshold, once there is a quarter of history) and `step:module-coupling` (threshold, once there are a few dozen commits per module), both from earlier decisions. `step:glossary` (blocking) came with [the glossaries against the code](2026-12-06-glossaries-against-the-code.md).
- `scripts/health/modes.mjs` puts each step and signal next to its expected mode. The board and the dashboard of the site show every mode and list each practice below its expected mode as a gap.
- A gap does not fail the `health` step. Failing on it would forbid writing the expectation down until it is met, and then there is nothing left to expect. The step fails when the expectation itself gets looser: when its id matches neither a step nor a signal, when its mode is unknown or its reason missing, or when it is gone or lower than in `HEAD`. That is the same ratchet as the floors. A signal moving from a floor to report-only already fails.

### Trend

- The site keeps the history next to the board, as `/health/history.json`, with no database. In `pages-build`, `scripts/site.mjs --history <url>` fetches the history it published last, appends the run it is building (commit, date, and the value and floor of each signal), keeps the last 100 runs, and publishes the result. A run of the same commit replaces the earlier one.
- A missing history (the first run, a 404), an unreachable one or one that does not parse starts a new history with the current run. It never fails the build. Malformed runs and values are dropped.
- Without `--history`, as on a laptop, the history is the current run alone, and the pages don't draw a trend.
- `scripts/health/trend.mjs` draws each sparkline as two SVG paths, the values and the floor as a dashed line on the same scale. A missing measurement breaks the line. The colours come from the page's CSS variables, so both themes apply. There is no chart library. The board draws its SVG with DOM calls, as it builds every row.
- `scripts/site.mjs` writes the board again with the history. `scripts/health.mjs` writes it without one.

### AI share

- `ai.assisted-commits` is the share of the commits on `main`, merges left out, whose message has a `Co-Authored-By:` trailer naming an AI assistant from a short, explicit list in `scripts/health/ai.mjs`: Claude, Copilot, Cursor, Codex, Gemini and Aider, matched as whole words. `ai.assisted-commits.recent` is the same over the last 30 days. The detail gives the counts per assistant.
- Both are report-only (`ai.*`). Who wrote a change says nothing of its quality, so neither a floor nor a ceiling would mean anything.
- The board and the dashboard of the site show the share beside the number of blocking steps and floors, in one sentence: AI assistants co-wrote this share of the commits on `main`, and since CI started, every push and pull request runs the same blocking steps and floors, whoever wrote it. It doesn't claim that every commit passed them, because the first commits came before the CI workflow.

## Consequences

- Moving a practice into its expected mode is a commit that sets a floor or removes `mode: 'report'`. The gap then disappears from the board, and the expectation stays as a record.
- A trailer is a convention, not proof. A change made with an assistant and committed without the trailer counts as human, and the share is a lower bound.
- When two pushes to `main` build in parallel, both extend the same history, and the later deployment drops the other's run. The `pages` concurrency group orders the deployments, not the builds. A lost run is a gap of one point in a sparkline.
- The history is public, as the board already is. It holds commit hashes, dates and numbers.
- `scripts/verify.mjs` changed in one place: the `mode` field. The AppHost's `CiPipeline.cs` ignores it.
