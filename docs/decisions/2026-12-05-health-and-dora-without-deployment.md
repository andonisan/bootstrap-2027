---
id: health-and-dora-without-deployment
title: "Project health as code, and DORA adapted to a repository without deployment"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [health, loop-test]
scope: [scripts/health.mjs, "scripts/health/**", health-baseline.json]
modules: []
tags: [ci, quality]
---

# Project health as code, and DORA adapted to a repository without deployment

## Context

Each check of `aspire do ci` says pass or fail. None says whether the repository is getting better or worse: coverage can drop from 99.6% to 99.1% and the check still passes. The numbers exist already, in the reports the pipeline writes. DORA's four keys measure delivery, but they assume deployments, and this repository has none and never will.

## Decision

- `scripts/health.mjs` measures each signal from a real report or command: coverage per assembly and of the web, the mutation scores, complexity gate offenders, duplication (jscpd), comment density, Vale, aislop and slopwatch findings, tests and skips (read from the source as the change checks read them), outdated npm and NuGet packages, the duration of each pipeline step, and the DORA keys. It writes `docs/health/health.json` and a static board, `docs/health/index.html`, with the report inside it. Both are generated and git ignores them. CI uploads them as an artifact.
- `health-baseline.json` gives each signal a floor (`min`) or a ceiling (`max`). `--raise` moves a floor to what was measured when that is better, and never back. The script fails when a signal is worse than its floor, when a measured signal has no floor, when a floor has no signal, and when the baseline is looser than in `HEAD` (lowered, removed, flipped, or made report-only).
- A floor can have a `noise` value, for a signal that varies between runs of the same code. A measurement passes while it is no further below the floor than the noise. `--raise` still moves the floor only up and keeps the noise. Widening the noise counts as loosening. `mutation.web` has one, 2 points: StrykerJS on GitHub's 2-vCPU runner measured 69.49 and then 69.07 on the same web code, because under load a mutant that times out on one run can finish with every test passing on the next. The API's mutation scores held at 100 on every run and have no noise. `stage.commit-minutes` has one too, from [CI in two stages](2026-12-06-ci-in-two-stages.md).
- A signal that changes without a commit here has no floor; it is listed under `reportOnly` with its reason: outdated packages (upstream releases), step durations (runner noise), the comments with an expiry day (allowed until their day), comment density (a ceiling at the measured value would fail any comment), and the DORA keys.
- DORA, adapted. A merge or push to `main` stands for a deployment.
  - Deployment frequency: changes that reached `main` per week, counting only those whose CI run on `main` was green when GitHub answers.
  - Lead time for changes: from the first commit of a change (the oldest commit of a merged branch) to its arrival on `main`, along the first-parent history. The board shows the median.
  - Change failure rate: the share of changes on `main` that a later commit reverts (`This reverts commit <sha>`) or names in a `Fixes: <sha>` trailer, or whose CI run on `main` was red.
  - Time to restore: how long `main`'s CI remains red until the next green run; without GitHub, the time from a failed change to the commit that reverts or fixes it. The median.
  - The source is git always, and GitHub Actions runs of `ci.yml` through `gh api` when it answers; otherwise the board says why it used git alone.
  - No floors yet: the repository started on 2026-12-05. Set them once `main` has a quarter of merges and runs.
- The board lists every signal with its value, its floor, its status and where it came from. It doesn't show progress bars or "how much is left".
- The board is one HTML file with the report inside it, so it opens from disk or from a CI artifact without a server. Its page builds the rows with `textContent`, and no value of the report reaches `innerHTML`.

## Consequences

- Health reads the reports of `api-coverage`, `web-test`, `mutation-api` and `mutation-web`. Its step depends on them, among others (`node scripts/verify.mjs --list` prints them). With no container runtime they skip, and the signals that need them skip too.
- Commits that fix a change on `main` should end with a `Fixes: <sha>` trailer, or the change failure rate cannot see them.
- A deliberate drop (deleting a dead module's tests) needs a commit that lowers the floor, and the script refuses it. That is on purpose: such a change says why in its pull request and is merged with the check red, or the signal is removed with its code.
