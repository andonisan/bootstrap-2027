---
id: ci-in-two-stages
title: "CI in two stages: a commit stage of small checks with a ceiling, then the acceptance stage"
status: accepted
date: 2026-12-06
supersedes: [ci-on-github-actions]
superseded-by: null
enforced-by: [test-unit-small, health, loop-lint, loop-test]
scope: [".github/workflows/ci.yml", scripts/verify.mjs, src/Bootstrap.AppHost/CiPipeline.cs, "tests/**/*.csproj"]
modules: []
tags: [ci, testing]
---

# CI in two stages: a commit stage of small checks with a ceiling, then the acceptance stage

## Context

CI was one job that ran every step of `scripts/verify.mjs` at once. A typo in a Markdown file or a warning in the build was reported after the whole job, 13 to 18 minutes, and the job's longest paths were mutation testing, the chaos and e2e AppHosts and the database tests. Jez Humble and David Farley's deployment pipeline, as DORA describes [continuous integration](https://dora.dev/capabilities/continuous-integration/), starts with a commit stage that gives feedback in a few minutes, and runs the slower acceptance tests only on a change that passed it. Google sorts tests by size, not by kind ([Software Engineering at Google, chapter 11](https://abseil.io/resources/swe-book/html/ch11.html)): a small test runs in one process with no network, disk or database, a medium one on one machine, with a database or localhost, and a large one across processes and containers.

The median step durations of seven green runs on `main` on 2026-12-06, in seconds: mutation-web 705, mutation-api 522, test-chaos 252, e2e 212, test-functional 183, model 152, specs 145, test-unit 115, semgrep 85, api-build 59, aislop 49, loop-test 42, ai-guard 32, sbom 31, test-analyzers 27, web-test 24, loop-lint 21, test-architecture 20, prose 19, api-restore 16, slopwatch 16, every other step under 15.

## Decision

- **A stage per step.** `scripts/verify.mjs` puts each step in the `commit` or the `acceptance` stage, and `--list` prints it. The commit stage is the build and what needs nothing more than the build: restore with the lock files, the `nuget` check, the build with warnings as errors, the small unit tests, the architecture and analyzer tests, the web's lint, types, layers, tests and build, and every lint of code, prose, decisions, workflows and comments, and gitleaks. Everything else is the acceptance stage: medium and large tests, coverage and complexity, mutation, the model, the e2e and chaos AppHosts, the specifications, Semgrep, Trivy, the SBOM, public-ready, aislop and health. A commit-stage step that depends on an acceptance step fails `--list`.
- **`CiPipeline.cs` adds two steps**, `commit-stage` and `acceptance-stage`, each depending on the steps of its stage, next to `ci`, which still depends on all of them. `aspire do commit-stage` is the quick check before a push.
- **`ci.yml` has two jobs.** `commit stage` runs `aspire do commit-stage`, without Playwright's browser or the Trivy database, and keeps its timings as an artifact. `acceptance stage` runs only when it passed (`needs: commit`), runs `aspire do acceptance-stage`, which builds again what it needs, and uploads the reports. The site jobs wait for the acceptance stage.
- **Test sizes.** Each project in `tests/` declares `<TestSize>`: `small` for the unit, architecture and analyzer tests, `medium` for the functional tests and the specifications (one PostgreSQL and one Mailpit on the machine), `large` for the chaos tests and the e2e host (the whole AppHost in containers). `Bootstrap.UnitTests` is small, and its classes that use `TestDatabase`, and one test of `PostgresHealthCheckTests`, are marked `[Trait("Size", "medium")]`. The commit stage's `test-unit-small` step runs the small projects ending in `.UnitTests` with `--filter-not-trait Size=medium --filter-not-trait Size=large` and without `BOOTSTRAP_TEST_CONNECTION`, so a test that needs the database and lacks its trait fails there. It also fails on a test project without a size. `test-unit` still runs every unit test, with the database and coverage, in the acceptance stage: the small ones run twice, which costs seconds, and the merged coverage still counts every unit test.
- **`test-unit` waits for `test-unit-small`.** Both run `Bootstrap.UnitTests` from the same `bin/Release`. `test-unit` measures coverage, and coverlet rewrites the assemblies there before the tests and restores them afterwards, so `test-unit-small` next to it could load an assembly half written and fail with a `BadImageFormatException`. The small tests take a few seconds. `scripts/release-output/release-output.test.mjs` checks the order.
- **What stays from [CI on GitHub Actions](2026-12-05-ci-on-github-actions.md).** The steps of `scripts/verify.mjs` are the only definition of the checks, and the workflow adds none. The actions are pinned to commit SHAs at versions at least a week old, the workflow has no permissions by default and each job gets only what it reads (`actions: read` only for the acceptance job, whose health step reads the workflow's runs), the checkout drops its credentials, one run per ref at a time, the caches, the fixed database image and the step that frees the runner's disk. `loop-lint` runs actionlint and zizmor over the workflow.
- **A ceiling on the commit stage.** `scripts/health.mjs` measures `stage.commit-minutes`, the minutes of the green `commit stage` job of the current run (in CI) or of the last run on `main` that has one (on a laptop, through `gh`). Its first three green runs on GitHub Actions took 3.6, 3.8 and 3.3 minutes (runs 47709800965, 47710041466 and 47712202571), against 13 to 18 for the old single job, so its floor is `max: 4` with `noise: 1`: a commit stage over five minutes fails `health`. The floor only tightens, like every floor.

## Consequences

- A change that breaks the build, a small test or a lint is red in a few minutes, and the runner minutes of the acceptance stage are not spent on it.
- The whole pipeline is longer: the acceptance job starts after the commit job and installs the tools, restores and builds again, about three minutes more on a green change. A shared build artifact would save part of it, at the cost of uploading and downloading the `bin/` folders between jobs.
- A medium test that loses its trait fails the commit stage, so the size label cannot drift from what the test does. A small test marked medium is not caught. It only runs later.
- On a laptop without `gh`, `stage.commit-minutes` cannot be measured. Once it has a floor, `health` prints SKIP there, as for any floor it cannot measure.
