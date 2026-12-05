---
id: module-boundaries
title: "Module boundaries are measured in the history, checked in the types and enforced by SQL Server"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-architecture, test-functional, test-unit, loop-test]
scope: [scripts/check-module-coupling.mjs, "scripts/coupling/**", src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs, src/Bootstrap.BuildingBlocks/Persistence/ModuleSqlUser.cs, "src/Modules/*/Bootstrap.Modules.*/Persistence/*Persistence.cs", tests/Bootstrap.ArchitectureTests/ContextMapTests.cs, tests/Bootstrap.Modules.Todos.FunctionalTests/ModuleUserTests.cs, "tests/Bootstrap.Modules.*.FunctionalTests/ModuleUsers.cs"]
modules: [Todos, Notifications]
tags: [architecture, modules, persistence, security]
---

# Module boundaries are measured in the history, checked in the types and enforced by SQL Server

## Context

The architecture tests already keep a module from referencing another module's project. Milan Jovanović lists the ways around them for modular monoliths, and they were all open here. Modules can stay apart in the references and still change together in every commit. A module could take another module's `DbContext` from the container. Any module can send raw SQL to any schema, since they all log in as the same user.

## Decision

- **Coupling in the history, report only.** `node scripts/check-module-coupling.mjs` reads the first-parent commits of `main` and, for each module, prints the share of the commits that touch it and also touch another module. A path belongs to a module when it is under `src/Modules/<Module>/` (its Contracts project counts), under `tests/Bootstrap.Modules.<Module>.*` or in a unit test folder named after it. On 2026-12-05, `main` had 46 first-parent commits: Notifications 3 of 6 (50%), Todos 3 of 11 (27%), all of them with each other. There is no threshold. Notifications has 6 commits in all, too few to tell a normal share from a bad one, and most of them built the outbox, which is a change to both sides by nature. A threshold comes once the history has a few dozen commits per module, and from then on it only tightens. Its tests run in `loop-test`. A step that prints the report is proposed in `docs/integration/hito-6.md`.
- **No module injects another module's `DbContext`.** `ContextMapTests.A_module_never_injects_another_modules_DbContext` looks at every constructor parameter and every type dependency of each module for a `DbContext` declared in another module. Today the project references already make it impossible. The test keeps it impossible if a reference is ever added.
- **One SQL Server login per module, with rights on its schema only.** `ModuleConnection<TContext>` (BuildingBlocks) reads two connection strings. `ConnectionStrings:bootstrap` is the deploy connection: it applies the module's migrations and creates the module's login. `ConnectionStrings:bootstrap-<schema>` is the module's own login, which its `DbContext` uses at run time. `ModuleSqlUser` creates the login if it is missing, or resets its password, adds the database user with the schema as its default, and grants `SELECT`, `INSERT`, `UPDATE` and `DELETE` on the schema and nothing else. The names and the password are sent as parameters, and the T-SQL quotes them itself. Without a module connection string, a module runs on the deploy connection, as before.
- **The functional tests run every module on its own login.** Both functional test projects set `bootstrap-todos` and `bootstrap-notifications` with logins named after their test database. Each project has its own logins. `ModuleUserTests` proves the running `TodosDbContext` uses the Todos login, that each login reads its own schema, and that SQL Server refuses it the other module's tables with error 229, for a `SELECT` and for a `DELETE`.

## Consequences

- With module logins, each module opens its own SqlClient pool instead of sharing one (see [the SQL limits](2026-12-05-request-timeout-and-sql-limits.md)). Both pools get the 5 s connect timeout and never block.
- `aspire start` doesn't set the module connection strings yet, so a local run still uses one login. The AppHost change that adds a password parameter and a connection string per module is proposed in `docs/integration/hito-6.md`, untested.
- The API's configuration still has the deploy credentials, because it migrates on start. Moving the migrations into a deploy step (an EF Core bundle run by `aspire do`) would leave the API with the module logins only. That is left for later.
- The deploy login needs `ALTER ANY LOGIN`. The development `sa` has it; a production deploy user would need it, or a database administrator would create the logins ahead.
