---
id: mutation-testing-in-ci
title: "Mutation testing runs in `ci`, as two steps"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [mutation-api, mutation-web]
scope: ["tests/Bootstrap.UnitTests/stryker-*.json", apps/web/stryker.config.json]
modules: []
tags: [tests, quality]
---

# Mutation testing runs in `ci`, as two steps

## Context

Coverage says a line ran. It does not say a test would fail if the line were wrong. Mutation testing changes the code and checks that a test fails. It is slow, so it could have its own command outside `ci`, if it took more than about three minutes.

## Decision

- Two steps. `mutation-api` runs Stryker.NET (the version of `.config/dotnet-tools.json`) four times, one after the other: the Todos domain (`tests/Bootstrap.UnitTests/stryker-config.json`), the outbox in BuildingBlocks (`stryker-messaging.json`), Notifications (`stryker-notifications.json`) and Flags (`stryker-flags.json`), with the MTP test runner. `mutation-web` runs StrykerJS on the web (`apps/web/stryker.config.json`, the Vitest runner). Each run has its break threshold, and `health` depends on both steps.
- The first version, Todos and the web alone, took 75 seconds from scratch on an M-series laptop and 91 seconds inside a clean `aspire do ci`, so mutation testing stays in `aspire do ci`.
- They were one step, which ran the four runs in a row after every API test step. On GitHub's 2-vCPU runner that step took 611 seconds (97 Todos, 177 the outbox, 45 Notifications, 287 the web) and was the end of the longest path of `aspire do ci`. Split, each step waits only for what it needs: `mutation-api` for `test-unit` and `mutation-web` for `web-test`. Each mutates code whose tests have passed. The web's run starts a minute in, alongside the API's build and tests.
- Stryker.NET builds the test project before it mutates. It used to build it in Release, the configuration `test-chaos`, `e2e` and `model` run from with `--no-build`, so its build could rewrite their assemblies while they ran. It now builds in a configuration of its own, `Mutation`, which writes `bin/Mutation` and `obj/Mutation` and nothing those steps read. A configuration of its own, rather than waiting for those steps, keeps mutation testing off the longest path. No project sets anything by configuration, so `Mutation` builds as Release does, without the optimizer, which mutation testing does not need.
- Stryker.NET runs as many mutants at once as the machine has cores (`--concurrency`, from `os.availableParallelism()` when the step starts), not its default of half of them.
- The break threshold sits just under the measured score: 95 for the API, which scored 100 (37 mutants killed, after tests for every rule message), and 65 for the web, which scored 65.63 (65.93 after the e2e commit added a test). Like the other floors, the thresholds only go up.
- Flags joined on 2026-12-07 with the same configuration as the other modules. It mutates the domain (`Domain/**`), the view of a flag (`Features/Flags/FlagView.cs`, with the `If-Match` version) and the provider that turns a stored setting into a feature definition (`Persistence/StoredFlagDefinitions.cs`): the code the unit tests exercise. The use cases and the queries behind them are left out, as in the other modules, because the functional tests cover them and Stryker.NET runs the unit tests only. The first run scored 78.57: 88 killed, 20 survived and 4 without coverage. Most were the error messages and the form field each one names, which no test read; a test now states each error, as Todos does. A flag key of length 0 was an equivalent mutant, since the kebab-case pattern already refuses an empty key. The length check now keeps the upper bound only. The rest were the 128-character bound of who made a change, the view of a selected flag's audience and the message of a setting that cannot be read, each now tested. Locally it scored 100. On GitHub's runner no test detected one mutant: the empty value of `UserList.None`, a static property set once per test process, so its mutant is active only when it is set before the tests that read it, which depends on the order they run in. `None` and `Nobody` are now computed on each read, Stryker.NET no longer mutates them as static values, and a test that reads them detects the mutant in any order. It scores 100: 110 mutants killed. On the same day, an outbox mutant that refuses an ordering key of exactly 100 characters passed every test in a run on GitHub's runner. Until then only the telemetry tests had detected it, by chance. A test now states that such a key is kept.
- StrykerJS keeps an incremental file in `.verify/stryker/`, which git ignores. A second run reuses it and takes a few seconds. A clean run, as in CI, mutates everything.

## Consequences

- On GitHub's runner, `aspire do ci` went from about 15 minutes to 9. `mutation-web` took 8 minutes there and `mutation-api` 5, both alongside the other steps. `mutation-web` is now the end of the longest path.
- The web's score is the weakest number in the repository: the UI components (`Button`, `ThemeToggle`, `ListsPage`) have mutants that no test notices. Raising it means tests that look at what a component renders, and then a higher break threshold.
- StrykerJS rewrites `tsconfig.json` through the TypeScript API, which TypeScript 7 does not have. `tsconfigFile` names a file that does not exist, so the rewrite is skipped. `vitest.related` is off, because Vitest 5 does not report related test files to the runner, which then doesn't find any test.
