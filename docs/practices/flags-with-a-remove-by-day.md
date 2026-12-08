---
id: flags-with-a-remove-by-day
title: "Release flags have a day to be removed by"
decisions: [feature-flags-in-code]
rules: []
steps: [flags, test-unit, test-functional, specs, e2e, model]
---

# Release flags have a day to be removed by

## Essence

A flag is declared in code with an owner and a kind. A release flag, the default kind, has a day to be removed by, and the build fails the day after. An ops or permission flag may have one, checked the same way. One gate says whether a flag is on.

## The problem it solves here

Flags stay in the code after the work they were for is done, and pile up. Their names drift between the API, the web and configuration. A hidden endpoint gives itself away when it answers 400 where a missing one answers 404. Here `due-dates` is a field of `TodosFlags`, with 2027-03-31 as its day. `RequireFlag` answers an empty 404 before anything else runs, and the web reads the keys that are on through `useFlag`.

## Sketch

```csharp
public static readonly FeatureFlag DueDates = new("due-dates", "...", "Todos", new DateOnly(2027, 3, 31));
```

The flags are in [`TodosFlags.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/TodosFlags.cs), the gate in [`FlagGate.cs`](../../src/Bootstrap.BuildingBlocks/Features/FlagGate.cs), and the web's side in [`features.ts`](../../apps/web/src/shared/api/features.ts).

## The cost

A flag is in four places: its field, its registration, its `RequireFlag` and its `useFlag`. The build fails on a calendar day, with no commit, until the flag goes or its day moves in a commit that says why.

## The signal that it is missing

`if (config["NewThing"] == "true")` scattered through the code. Flags whose owner left. A flag that has been on everywhere for a year.

## When not to apply it

For a permanent setting, such as a limit an operator tunes, a flag is the wrong tool. Use configuration with a validated option.

## What enforces it

- `flags` fails on a release flag without a remove-by day, or on a flag past its day.
- `test-unit` checks the catalog and the gate. `test-functional` and `specs` test each flag on and off. `e2e` runs with the flag on, as the AppHost sets it.
- `model` lists each flag and the endpoints it hides.

## Where it comes from

Pete Hodgson, ["Feature Toggles (aka Feature Flags)"](https://martinfowler.com/articles/feature-toggles.html), on the carrying cost of each flag and on removing flags once their work is done.

## Decision

[Feature flags: a catalog in code, one gate, state from configuration](../decisions/2026-12-06-feature-flags-in-code.md).
