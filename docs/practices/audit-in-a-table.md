---
id: audit-in-a-table
title: "An audit table written in the same save"
decisions: [flags-managed-from-a-screen]
rules: []
steps: [test-unit, test-functional]
---

# An audit table written in the same save

## Essence

Each change raises a domain event, and the module's `DbContext` writes it as a row of an append-only table in the same transaction as the change: what, from what, to what, who and when. The state stays in its own row; the audit is a record, not the source.

## The problem it solves here

A flag that was on yesterday is off today, and someone asks who turned it off. Without an audit, the answer is in nobody's memory. Event sourcing would answer it, at the cost of rebuilding every setting from its events, which three flags do not need. Here `FlagSetting.Change` raises `FlagChanged`, and [`FlagsDbContext`](../../src/Modules/Flags/Bootstrap.Modules.Flags/Persistence/FlagsDbContext.cs) adds a `FlagChange` row for it before saving, so a change and its audit commit or fail together.

## Sketch

```csharp
foreach (var changed in raised.OfType<FlagChanged>())
    Changes.Add(FlagChange.Of(changed));
```

"Who" is the session's opaque user id (`ChangedBy` in [`Keys.cs`](../../src/Modules/Flags/Bootstrap.Modules.Flags/Domain/Keys.cs)), never a name or a mail.

## The cost

A table that only grows, and a second row per change. Only the tests read it yet. There is no screen for the history, and no job prunes it.

## The signal that it is missing

An `UpdatedBy` column that only knows the last person. Audit written by a second call after the save, which a crash in between loses. Names and mails copied into a log table, which then holds personal data.

## When not to apply it

When the history is the product (a ledger, an order's life), event sourcing or a proper history model fits better. For data nobody will ever ask about, the table is weight.

## What enforces it

- `test-unit` checks that a change raises `FlagChanged` with from and to, that saving it writes the row in the same save (synchronous or not), and that a choice equal to the current one raises nothing.
- `test-functional` checks through the API that a change leaves a row with the caller's user id and the states before and after, and that saving a flag as it is doesn't add a row.

## Where it comes from

This repository's own choice, set against Martin Fowler's ["Event Sourcing"](https://martinfowler.com/eaaDev/EventSourcing.html), whose audit comes from rebuilding the state. Here the state is a row and the audit is beside it.

## Decision

[Feature flags: kinds, ops and permission state in the database, managed from a screen](../decisions/2026-12-06-flags-managed-from-a-screen.md).
