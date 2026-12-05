---
id: mutation-testing-in-ci
title: "Mutation testing runs in `ci`, as its own step"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [mutation]
scope: ["tests/Bootstrap.UnitTests/stryker-*.json", apps/web/stryker.config.json]
modules: []
tags: [tests, quality]
---

# Mutation testing runs in `ci`, as its own step

## Context

Coverage says a line ran. It does not say a test would fail if the line were wrong. Mutation testing changes the code and checks that a test fails. It is slow, so it could have its own command outside `ci`, if it took more than about three minutes.

## Decision

- The `mutation` step runs Stryker.NET 5.1.0 on the Todos domain (`tests/Bootstrap.UnitTests/stryker-config.json`, the MTP test runner) and then StrykerJS 10.1.1 on the web (`apps/web/stryker.config.json`, the Vitest runner).
- The whole step took 75 seconds from scratch on an M-series laptop when run alone, and 91 seconds inside a clean `aspire do ci` (2 minutes 42 seconds in all), so it stays in `aspire do ci`. It runs after the test steps, because Stryker.NET builds the same projects.
- The break threshold sits just under the measured score: 95 for the API, which scored 100 (37 mutants killed, after tests for every rule message), and 65 for the web, which scored 65.63 (65.93 after the e2e commit added a test). Like the other floors, the thresholds only go up.
- StrykerJS keeps an incremental file in `.verify/stryker/`, which git ignores. A second run reuses it and takes a few seconds. A clean run, as in CI, mutates everything.

## Consequences

- The web's score is the weakest number in the repository: the UI components (`Button`, `ThemeToggle`, `ListsPage`) have mutants that no test notices. Raising it means tests that look at what a component renders, and then a higher break threshold.
- StrykerJS rewrites `tsconfig.json` through the TypeScript API, which TypeScript 7 does not have. `tsconfigFile` names a file that does not exist, so the rewrite is skipped. `vitest.related` is off, because Vitest 5 does not report related test files to the runner, which then doesn't find any test.
