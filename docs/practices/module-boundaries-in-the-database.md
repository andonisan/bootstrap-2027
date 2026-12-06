---
id: module-boundaries-in-the-database
title: "Module boundaries hold down to the database"
decisions: [postgresql-instead-of-sql-server]
rules: []
steps: [test-architecture, test-functional, module-coupling]
---

# Module boundaries hold down to the database

## Essence

Each module connects to PostgreSQL with its own role, with rights on its own schema only. No module injects another module's `DbContext`. The history shows how often two modules change together.

## The problem it solves here

The architecture tests kept modules from referencing each other's projects, and there were still ways around them. A module could take another's `DbContext` from the container. Any module could send raw SQL to any schema, since they all logged in as the same user. Now `ModuleRole` grants each role `SELECT`, `INSERT`, `UPDATE` and `DELETE` on its schema, and PostgreSQL refuses the rest with SQLSTATE 42501.

## Sketch

```text
ConnectionStrings:bootstrap            -> migrations, creates the module roles
ConnectionStrings:bootstrap-todos      -> Username=bootstrap_todos  (schema todos only)
ConnectionStrings:bootstrap-notifications -> Username=bootstrap_notifications
```

The roles are made in [`ModuleRole.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/ModuleRole.cs) and read in [`ModuleConnection.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs).

## The cost

A password parameter per module in the AppHost, and a connection pool per module. The API still has the deploy credentials, because it migrates on start. The deploy role needs `CREATEROLE`.

## The signal that it is missing

Queries that join tables of two modules. One module reading another's table "just for a report". Commits that always touch two modules.

## When not to apply it

In an app with one module, one role is enough. When modules become services with their own databases, the database itself is the boundary.

## What enforces it

- `ContextMapTests.A_module_never_injects_another_modules_DbContext` and `ModuleBoundaryTests` in `test-architecture`.
- `ModuleUserTests` in `test-functional`: each role reads its own schema, and PostgreSQL refuses it the other modules' tables.
- `module-coupling` reports, per module, the share of commits on `main` that touch another module. It is report only until the history is long enough for a threshold.

## Where it comes from

Milan Jovanović, ["How to keep your data boundaries intact in a modular monolith"](https://www.milanjovanovic.tech/blog/how-to-keep-your-data-boundaries-intact-in-a-modular-monolith).

## Decision

[PostgreSQL, and what it brings that was made by hand](../decisions/2026-12-06-postgresql-instead-of-sql-server.md).
