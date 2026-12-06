---
id: module-boundaries-in-the-database
title: "Module boundaries hold down to the database"
decisions: [module-boundaries]
rules: []
steps: [test-architecture, test-functional, module-coupling]
---

# Module boundaries hold down to the database

## Essence

Each module logs in to SQL Server with its own login, with rights on its own schema only. No module injects another module's `DbContext`. The history shows how often two modules change together.

## The problem it solves here

The architecture tests kept modules from referencing each other's projects, and there were still ways around them. A module could take another's `DbContext` from the container. Any module could send raw SQL to any schema, since they all logged in as the same user. Now `ModuleSqlUser` grants each login `SELECT`, `INSERT`, `UPDATE` and `DELETE` on its schema, and SQL Server refuses the rest with error 229.

## Sketch

```text
ConnectionStrings:bootstrap            -> migrations, creates the module logins
ConnectionStrings:bootstrap-todos      -> User ID=bootstrap_todos   (schema todos only)
ConnectionStrings:bootstrap-notifications -> User ID=bootstrap_notifications
```

The logins are made in [`ModuleSqlUser.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/ModuleSqlUser.cs) and read in [`ModuleConnection.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs).

## The cost

A password parameter per module in the AppHost, and a SqlClient pool per module. The API still has the deploy credentials, because it migrates on start. The deploy login needs `ALTER ANY LOGIN`.

## The signal that it is missing

Queries that join tables of two modules. One module reading another's table "just for a report". Commits that always touch two modules.

## When not to apply it

In an app with one module, one login is enough. When modules become services with their own databases, the database itself is the boundary.

## What enforces it

- `ContextMapTests.A_module_never_injects_another_modules_DbContext` and `ModuleBoundaryTests` in `test-architecture`.
- `ModuleUserTests` in `test-functional`: each login reads its own schema, and SQL Server refuses it the other's tables.
- `module-coupling` reports, per module, the share of commits on `main` that touch another module. It is report only until the history is long enough for a threshold.

## Where it comes from

Milan Jovanović, ["How to keep your data boundaries intact in a modular monolith"](https://www.milanjovanovic.tech/blog/how-to-keep-your-data-boundaries-intact-in-a-modular-monolith).

## Decision

[Module boundaries are measured in the history, checked in the types and enforced by SQL Server](../decisions/2026-12-05-module-boundaries.md).
