---
id: module-boundaries
title: "Module boundaries are measured in the history, checked in the types and enforced by SQL Server"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: postgresql-instead-of-sql-server
enforced-by: [module-coupling, test-architecture, test-functional, test-chaos, e2e, test-unit, loop-test]
scope: [src/Bootstrap.AppHost/AppHost.cs, scripts/check-module-coupling.mjs, "scripts/coupling/**", src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs, src/Bootstrap.BuildingBlocks/Persistence/ModuleRole.cs, "src/Modules/*/Bootstrap.Modules.*/Persistence/*Persistence.cs", tests/Bootstrap.ArchitectureTests/ContextMapTests.cs, tests/Bootstrap.Modules.Todos.FunctionalTests/ModuleUserTests.cs, "tests/Bootstrap.Modules.*.FunctionalTests/ModuleUsers.cs"]
modules: [Todos, Notifications]
tags: [architecture, modules, persistence, security]
---

# Module boundaries are measured in the history, checked in the types and enforced by SQL Server

Superseded by [PostgreSQL instead of SQL Server, and what it brings that was made by hand](2026-12-06-postgresql-instead-of-sql-server.md): the logins per module are PostgreSQL roles now. The coupling report and the rule against injecting another module's `DbContext` stay, and the new decision says so.

## Context

The architecture tests already keep a module from referencing another module's project. Milan Jovanović lists the ways around them for modular monoliths, and they were all open here. Modules can stay apart in the references and still change together in every commit. A module could take another module's `DbContext` from the container. Any module can send raw SQL to any schema, since they all log in as the same user.

## Decision

- **Coupling in the history, report only.** `node scripts/check-module-coupling.mjs` reads the first-parent commits of `main` and, for each module, prints the share of the commits that touch it and also touch another module. A path belongs to a module when it is under `src/Modules/<Module>/` (its Contracts project counts), under `tests/Bootstrap.Modules.<Module>.*` or in a unit test folder named after it. On 2026-12-05, `main` had 46 first-parent commits: Notifications 3 of 6 (50%), Todos 3 of 11 (27%), all of them with each other. There is no threshold. Notifications has 6 commits in all, too few to tell a normal share from a bad one, and most of them built the outbox, which is a change to both sides by nature. A threshold comes once the history has a few dozen commits per module, and from then on it only tightens. Its tests run in `loop-test`, and the `module-coupling` step prints the report.
- **No module injects another module's `DbContext`.** `ContextMapTests.A_module_never_injects_another_modules_DbContext` looks at every constructor parameter and every type dependency of each module for a `DbContext` declared in another module. Today the project references already make it impossible. The test keeps it impossible if a reference is ever added.
- **One SQL Server login per module, with rights on its schema only.** `ModuleConnection<TContext>` (BuildingBlocks) reads two connection strings. `ConnectionStrings:bootstrap` is the deploy connection: it applies the module's migrations and creates the module's login. `ConnectionStrings:bootstrap-<schema>` is the module's own login, which its `DbContext` uses at run time. `ModuleSqlUser` creates the login if it is missing, or resets its password, adds the database user with the schema as its default, and grants `SELECT`, `INSERT`, `UPDATE` and `DELETE` on the schema and nothing else. The names and the password are sent as parameters, and the T-SQL quotes them itself. Without a module connection string, a module runs on the deploy connection, as before.
- **`aspire start` runs every module on its own login.** The AppHost has a generated password parameter per module (`todos-sql-password`, `notifications-sql-password`, kept in its user secrets) and gives the API `ConnectionStrings__bootstrap-todos` and `ConnectionStrings__bootstrap-notifications`: the database's connection string followed by `User ID=bootstrap_<schema>;Password=...`. SqlClient keeps the last `User ID` and `Password` of a string. The logins are created with `CHECK_POLICY = OFF`, so the password policy doesn't apply. The chaos tests and the e2e tests start this AppHost, so they run on the module logins too. On 2026-12-05, after an `aspire start --isolated`, the API's sessions on `bootstrap` were `bootstrap_todos` and `bootstrap_notifications`, plus `sa` for the database's health check, and Mailpit received the assignment mail.
- **The functional tests run every module on its own login.** Both functional test projects set `bootstrap-todos` and `bootstrap-notifications` with logins named after their test database. Each project has its own logins. `ModuleUserTests` proves the running `TodosDbContext` uses the Todos login, that each login reads its own schema, and that SQL Server refuses it the other module's tables with error 229, for a `SELECT` and for a `DELETE`.

## Consequences

- With module logins, each module opens its own SqlClient pool instead of sharing one (see [the SQL limits](2026-12-05-request-timeout-and-sql-limits.md)). Both pools get the 5 s connect timeout and never block.
- The API's configuration still has the deploy credentials, because it migrates on start. Moving the migrations into a deploy step (an EF Core bundle run by `aspire do`) would leave the API with the module logins only. That is left for later.
- The deploy login needs `ALTER ANY LOGIN`. The development `sa` has it; a production deploy user would need it, or a database administrator would create the logins ahead.
