---
id: flags-managed-from-a-screen
title: "Feature flags: kinds, ops and permission state in the database, managed from a screen"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [flags, test-unit, mutation-api, test-functional, test-architecture, model, web-test, e2e]
scope: ["src/Modules/Flags/**", "src/Bootstrap.BuildingBlocks/Features/**", src/Bootstrap.BuildingBlocks/Authorization/Caller.cs, src/Modules/Todos/Bootstrap.Modules.Todos/Features/TodosFlags.cs, "apps/web/src/pages/flags/**", scripts/check-flags.mjs, tools/Bootstrap.Model/Flags.cs, "tests/Bootstrap.Modules.Flags.FunctionalTests/**"]
modules: [Flags, Todos]
tags: [architecture, api, web, accessibility]
---

# Feature flags: kinds, ops and permission state in the database, managed from a screen

This decision complements [Feature flags: a catalog in code, one gate, state from configuration](2026-12-06-feature-flags-in-code.md), which is still accepted and unchanged. The catalog in code, the gate, the kill switch and the 404 of a hidden endpoint work as it says. This decision carries out its "next phase" with one change to it: only release flags need a remove-by day.

## Context

Every flag until now is a release flag: unfinished work turned off until it is done, with a day to be removed by. Pete Hodgson names three other kinds, with other lifetimes. An operator turns an **ops** flag off under load, and the flag exists as long as the feature it switches. With a **permission** flag, some users get a feature, for as long as the team chooses. Users of an **experiment** are split into cohorts until a decision is taken. A remove-by day on an ops or permission flag would fail the build on a date with no meaning.

The kinds also change at different speeds and by different hands. A release flag changes with a deploy, and its state belongs to the deploy's configuration. Ops flags go off in minutes, by an operator's hand, and the audience of a permission flag changes when someone decides it, both without a deploy. Ops and permission flags need a store that changes at runtime, a screen to change it, and a record of who changed it.

Sign-in is in place (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`), with the `flags.manage` permission granted to `admin`.

## Decision

- **A kind on every flag.** `FeatureFlag` gains `Kind`: `Release` (the default), `Ops`, `Experiment` or `Permission`. `FeatureFlagCatalog` refuses a release flag without a remove-by day. The other kinds may have one. The `flags` step checks the same rule against the model. The first ops flag is `live-refresh`, which makes the web read the lists every 10 seconds. The first permission flag is `hide-completed`, a checkbox that hides done items.
- **The kind picks the store.** Release and experiment flags have their state in configuration, as before. A release flag's state is part of a deploy. An experiment's cohorts are Microsoft.FeatureManagement allocations, which configuration already expresses. Ops and permission flags have their state in the database. The gate is unchanged.
- **A Flags module for the stored state.** It has its own schema, `flags`, and its own role, like Todos and Notifications, and the architecture tests check it like any other module. BuildingBlocks keeps the catalog, the gate, the kill switch and the targeting context, which every module uses. The module replaces `IFeatureDefinitionProvider` and nothing else. Its provider reads an ops or permission flag from the module's table and hands any other flag to the configuration provider of Microsoft.FeatureManagement. `IFlagGate`, `RequireFlag`, `GET /api/features` and `useFlag` are as they were.
- **The kill switch first.** The gate checks `FeatureFlags:ForceOff:<key>` before any provider. An operator can turn a stored flag off without the screen, the database or a sign-in.
- **Three states.** A stored flag is `Off`, `On` for everyone, or on for a `Selected` audience. Only a permission flag can be selected. An ops flag is off or on. The audience is a set of roles, at most 50 user ids, and a percentage of everyone else signed in.
- **Targeting through Microsoft.FeatureManagement.** A selected flag becomes its `TargetingFilter`, with the roles as groups at 100% and the percentage as the default rollout. The targeting context comes from the session: the opaque `sub` as the user id and the roles as groups (`SessionTargeting`). The library's own HTTP accessor reads `Identity.Name`, a display name here, and is left out. The old warning about Minimal APIs was about `FeatureGateAttribute`, an MVC filter. `IFeatureManager` evaluates the targeting filter, and the gate calls it from any endpoint. The filter hashes the user id with the flag's key. A user gets the same answer on every request and in every session. A caller without a session has no context, and a selected flag is off for them.
- **HybridCache in front of the table.** The provider reads each stored flag through HybridCache, in memory, for 30 seconds. Saving a flag removes its entry on the instance that saved it.
- **Optimistic concurrency over HTTP.** Each setting has a version, its row's `xmin` since [PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md). `GET /api/admin/flags` returns it as `version`, and `PUT /api/admin/flags/{key}` requires it back in `If-Match`, as a strong entity tag. A stale version gets a 409 with `current` in the problem: the flag as it is now. The screen shows what changed without a second request. A missing or malformed `If-Match` gets a 400 on `IfMatch`. The API's errors are a closed set without a 428, and the 400 tells the client the same thing.
- **An audit table beside the state.** Every change raises `FlagChanged`, and the module's `DbContext` adds it to `flags.Changes` in the same save: key, from (JSON), to (JSON), by and at. "By" is the session's opaque user id, never a name or a mail. The setting's row is the state. The audit is a record, and no code rebuilds a state from it. A save that doesn't change the setting doesn't add a row.
- **A row per stored flag at startup.** After its migrations, the module adds an `Off` setting for each ops or permission flag of the catalog that has none, and moves a setting whose kind changed. Each stored flag then has a version to change it against. The module leaves alone a setting the catalog dropped. That flag is off, because the gate checks the catalog first.
- **The admin API.** `GET /api/admin/flags` (the roles and every flag of the catalog, with the states it can take here) and `PUT /api/admin/flags/{key}` require `flags.manage` and the administration rate limit. A release or experiment flag gets a 422, because its state is in configuration.
- **The screen.** `/admin/flags` is in `apps/web/src/pages/flags/`. The header links to it when `/auth/user` brings `flags.manage`, and the route redirects to `/` without it. It uses native controls and the platform's own dialog:
  - the state of each flag is a group of radios in a `fieldset` with its `legend`, because a flag has three states and a switch has two;
  - saving asks for confirmation in a native `<dialog>`, and a 409 opens another, with the flag as it is now;
  - a polite `role="status"` for "saved" and a `role="alert"` for the 409 alone are in the page from the first render, and screen readers announce what is written into them;
  - a field's error is linked with `aria-describedby` and marks the control with `aria-invalid`;
  - the buttons are always enabled, and a second submit while one is saving is ignored;
  - TanStack Query loads the server's values before the form is drawn, reads the flags once per visit (`refetchOnWindowFocus: false`) because every read spends the administration rate limit, keys the form by the flag's version to reset it when the version changes, invalidates `['features']` after a save, and on a 409 invalidates the flags and waits for them before the form resets;
  - the page is in `pages/`, without a new entity, and without effects, as Biome requires.
- **Tests.** Unit tests cover the domain, the catalog, the targeting context, the kill switch and the provider. Functional tests on PostgreSQL cover the 403, the 409 with `current`, the 400 without `If-Match`, the 422s, the audit row, the kill switch over a stored `On`, the cache removed on save, and the audience by role, user and percentage. Web tests cover the screen and the two new flags. An e2e test signs in as the admin of the setup project and runs axe on the screen. It is in a Playwright project of its own that runs after the others, one test at a time, because a flag is global state.

## Consequences

- An ops or permission flag needs the database. A state that can't be read is off, as before, and a database outage turns these flags off. An ops flag then fails safe, and a permission flag hides its feature.
- With more than one instance, another instance can serve the old state for up to 30 seconds after a save. There is no second-level cache or backplane. The kill switch, read from configuration on every request, turns a flag off everywhere at once.
- Flag state is in configuration or in the database, by kind. The dashboard's Flags view shows each flag's kind and its store.
- The catalog accepts experiment flags, and this decision builds no experiment. Their allocations would come from configuration, and no flag uses one yet.
- Changing the kind of a flag is a code change. A release flag moved to ops starts off in the database, whatever configuration said.
