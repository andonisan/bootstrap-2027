---
id: flag-kinds
title: "Release, ops, experiment and permission flags"
decisions: [flags-managed-from-a-screen, feature-flags-in-code]
rules: []
steps: [flags, test-unit, test-functional, model]
---

# Release, ops, experiment and permission flags

## Essence

Each flag is declared with its kind, from Pete Hodgson's list. Release flags have a day to be removed by and their state in configuration. An ops or permission flag exists as long as its feature, with its state in the database, where an admin changes it at runtime.

## The problem it solves here

A remove-by day on `live-refresh`, which an operator turns off under load, would fail the build on a date with no meaning. With `hide-completed` in configuration, one more user in would take a deploy. State in two stores, without a rule for which, is hard to find. Here the kind is a field of the flag in [`TodosFlags.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/TodosFlags.cs). The catalog checks it, and the provider in the Flags module reads it to pick the store.

## Sketch

```csharp
public static readonly FeatureFlag LiveRefresh = new("live-refresh", "...", "Todos", RemoveBy: null, FlagKind.Ops);
```

In [`StoredFlagDefinitions.cs`](../../src/Modules/Flags/Bootstrap.Modules.Flags/Persistence/StoredFlagDefinitions.cs), a flag with stored state comes from PostgreSQL, and any other from the `FeatureManagement` section.

## The cost

Flag state is in configuration or in the database, and a reader needs the kind to know which. Changing a flag's kind is a code change, and its state moves by hand. An ops flag starts off in the database whatever configuration said.

## The signal that it is missing

A flag that has been "temporary" for two years with its remove-by day moved six times. A config change and a deploy to let one customer try a feature. An operator who cannot turn off a costly feature without a release.

## When not to apply it

With a few release flags and no runtime changes, one kind and configuration is enough. Add the kinds when the first flag is not about unfinished work.

## What enforces it

- `flags` fails on a release flag without a remove-by day, and on any flag past the day it has.
- `test-unit` checks that the catalog refuses a release flag without a day, and that only ops and permission flags have stored state.
- `test-functional` checks that the server keeps a setting for each ops and permission flag and none for a release flag, and that a release flag answers 422 on the admin API.
- `model` reads each flag's kind into `docs/model/model.json`, and the dashboard shows it.

## Where it comes from

Pete Hodgson, ["Feature Toggles (aka Feature Flags)"](https://martinfowler.com/articles/feature-toggles.html), on the four categories of toggle, their longevity and their dynamism, and on keeping each kind's configuration where it changes.

## Decision

- [Feature flags: kinds, ops and permission state in the database, managed from a screen](../decisions/2026-12-06-flags-managed-from-a-screen.md).
- [Feature flags: a catalog in code, one gate, state from configuration](../decisions/2026-12-06-feature-flags-in-code.md).
