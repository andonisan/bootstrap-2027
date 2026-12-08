---
id: same-checks-on-a-laptop-and-in-ci
title: "The same checks on a laptop and in CI"
decisions: [ci-in-two-stages, skip-fails-in-ci, scanners-cli-or-container]
rules: []
steps: [loop-lint, semgrep, gitleaks, trivy]
---

# The same checks on a laptop and in CI

## Essence

The steps of `aspire do ci` are the one definition of the checks. CI runs them as they are, with `CI` set, split into `aspire do commit-stage` and `aspire do acceptance-stage`. A step runs its tool as a CLI, else in a pinned container, else prints SKIP with the reason, and in CI a SKIP fails.

## The problem it solves here

"Green before a merge" was a promise while the checks ran only on laptops. A workflow that adds its own steps drifts from what a developer runs, and a step that skips in CI lets a merge through with a check that never ran. Here the workflow's two jobs run `aspire do commit-stage` and `aspire do acceptance-stage`, which don't add a step of their own, and `scripts/verify.mjs` turns a SKIP into a FAIL when `CI` is set.

## Sketch

```text
laptop: aspire do ci          -> SKIP: no container runtime (the rest still runs)
CI:     CI=1 aspire do acceptance-stage -> FAIL: SKIP is a failure in CI
```

The workflow is [`ci.yml`](../../.github/workflows/ci.yml), and the steps are in [`verify.mjs`](../../scripts/verify.mjs).

## The cost

The CI runner has to provide each tool, a container runtime and the `aspire` CLI, and each job frees space on the runner's disk first. The acceptance job builds again what it needs, since a job starts on a clean runner.

## The signal that it is missing

"Works on my machine." A CI file with commands nobody runs locally. A green build where a step printed "skipped".

## When not to apply it

For a step that needs a secret or a deployment target CI has and a laptop cannot, the laptop skips it. This repository has none.

## What enforces it

- `loop-lint` runs actionlint and zizmor over the workflow.
- `semgrep`, `gitleaks` and `trivy` run as a CLI or a pinned container, on a laptop and in CI.
- The SKIP rule is code in `scripts/verify.mjs`, which each CI run uses with `CI` set. It has no step of its own.

## Where it comes from

Jez Humble and David Farley, with DORA, ["Continuous integration"](https://dora.dev/capabilities/continuous-integration/). Martin Fowler, ["Continuous Integration"](https://martinfowler.com/articles/continuousIntegration.html).

## Decision

[CI in two stages](../decisions/2026-12-06-ci-in-two-stages.md), [a SKIP is a failure in CI](../decisions/2026-12-05-skip-fails-in-ci.md), and [security scanners: Semgrep, gitleaks and Trivy, CLI or container](../decisions/2026-12-05-scanners-cli-or-container.md).
