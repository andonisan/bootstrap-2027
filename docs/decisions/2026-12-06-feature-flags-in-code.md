---
id: feature-flags-in-code
title: "Feature flags: a catalog in code, one gate, state from configuration"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [flags, test-unit, test-functional, specs, e2e, model]
scope: ["src/Bootstrap.BuildingBlocks/Features/**", "src/Modules/*/Bootstrap.Modules.*/Features/**", src/Bootstrap.AppHost/AppHost.cs, apps/web/src/shared/api/features.ts, scripts/check-flags.mjs, tools/Bootstrap.Model/Flags.cs]
modules: [Todos]
tags: [architecture, api, web]
---

# Feature flags: a catalog in code, one gate, state from configuration

## Context

A piece of work that takes more than one pull request either waits on a long branch or reaches `main` half done. A flag lets it reach `main` turned off, and lets someone turn it off again in production without a deploy. Flags also go wrong in known ways. They stay in the code after the work they were for is done, and pile up. Their names drift between the API, the web and configuration. And a hidden endpoint gives itself away when it answers 400 or 403 where a missing one answers 404.

The first flag is `due-dates`. It guards changing the due date of an item that already exists: `PUT /api/lists/{listId}/items/{itemId}/due-date` and the date field of each item in the web. Giving an item a due date when it is added stays outside it.

## Decision

- **A catalog in code.** A flag is a `FeatureFlag` (key, description, owner, remove-by day) held in a field of its module (`TodosFlags.DueDates`) and registered by the module with `AddFeatureFlag`. `FeatureFlagCatalog` refuses at startup a key that isn't kebab-case, a key declared twice, and a flag with an empty description or owner. A flag outside the catalog is never on.
- **One gate.** `IFlagGate` (`src/Bootstrap.BuildingBlocks/Features/`) is the only code that says whether a flag is on, and endpoints and `GET /api/features` ask it. `FlagGate` checks, in this order: is the flag in the catalog, is its kill switch on, and what does the state say. A state that can't be read is off.
- **The state comes from configuration.** Microsoft.FeatureManagement reads the standard `FeatureManagement` section (`FeatureManagement:due-dates = true`) through its `IFeatureDefinitionProvider`. That provider is the only part that knows where the state is stored.
- **A kill switch above the state.** `FeatureFlags:ForceOff:<key> = true` turns a flag off whatever its state says, today and after the state moves out of configuration.
- **Off by default.** With nothing configured, a flag is off, so a deploy that forgets its configuration hides unfinished work instead of showing it. The AppHost turns `due-dates` on (`FeatureManagement__due-dates`). Development, the end-to-end tests and the chaos tests all run through the AppHost, so every flagged piece is exercised before it reaches production. The functional tests and the specifications set the same state on their own server, and test the flag off as well.
- **Off looks like missing.** `.RequireFlag(flag)` on an endpoint wraps its whole request delegate. With the flag off, it answers an empty 404 before the body is read and before any filter, validation or domain rule. The status-code pages then write the same problem a route that doesn't exist gets.
- **The web asks, and hides.** `GET /api/features` lists the keys that are on for the caller. `useFlag` in `apps/web/src/shared/api/` reads it, typed by the keys the web knows (`FLAGS`, checked against the model). A flag is off while the list loads and when the list fails to load.
- **A day to be removed by.** The model extractor reads each flag and the endpoints that require it into `docs/model/model.json`, and the dashboard shows them in its Flags view. The `flags` step (`scripts/check-flags.mjs`) fails on a flag without a remove-by day, or on any day after it. When the work is done, the flag, its field, its `RequireFlag` and its `useFlag` go in one commit. Moving the day is a commit that says why.

## Next phase: flags managed from an admin screen

The next phase brings sign-in (Keycloak behind a BFF) and an admin role that manages the flags from a screen, with their state stored in the database. It depends on the sign-in: who may change a flag, and who a flag is on for, both need a user. That phase:

- replaces the configuration provider with one that reads the state from the database. Endpoints, `RequireFlag`, `GET /api/features` and the web stay as they are, because they only talk to `IFlagGate`;
- keeps the catalog in code. The database stores a state per key of the catalog, and a key it doesn't know is never on;
- keeps the configuration kill switch above the stored state, so an operator can turn a flag off without the admin screen, the database or a sign-in;
- makes "on for the caller" mean something: by role or by user, through the targeting of Microsoft.FeatureManagement, behind the same gate.

Sign-in is in place (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`). The permission `flags.manage`, granted to the `admin` role, guards `GET /api/admin/flags`, which reads the catalog and the state of each flag for the screen to come. The table and the screen came later, with [flags managed from a screen](2026-12-06-flags-managed-from-a-screen.md). `GET /api/features` is still anonymous. Which flags are on is public, and the web reads it before it knows the user.

## Consequences

- A flag is in four places: the field, its registration, its `RequireFlag` and its `useFlag`. The model and the `flags` step list them, so removing a flag is a search.
- A flagged endpoint stays in the OpenAPI document, with its 404. The contract describes the API with every flag on.
- The `flags` step depends on the calendar. On 2027-04-01 the build fails until `due-dates` is removed or its day moves. That failure is the point of the step.
- Testing a flag off needs care, because the state is per server. The functional test turns the kill switch on for the running server inside the collection that runs alone, and turns it back off. The specifications start a second server on the same database, without the outbox's background services, so it doesn't take messages from the first.
- `RequireFlag` on a route group is not modelled. The extractor stops on it rather than leaving the model silent about which endpoints a flag hides.
