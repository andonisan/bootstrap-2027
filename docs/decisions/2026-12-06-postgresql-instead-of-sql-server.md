---
id: postgresql-instead-of-sql-server
title: "PostgreSQL as the database, and what it brings that was made by hand"
status: accepted
date: 2026-12-06
supersedes: [request-timeout-and-sql-limits, module-boundaries]
superseded-by: null
enforced-by: [api-build, test-unit, test-functional, test-chaos, specs, test-architecture, module-coupling, web-test, model, sbom, e2e, loop-test]
scope: [src/Bootstrap.AppHost/AppHost.cs, src/Bootstrap.AppHost/PostgresImage.cs, "src/Bootstrap.BuildingBlocks/Persistence/**", "src/Bootstrap.BuildingBlocks/Http/**", src/Bootstrap.BuildingBlocks/Messaging/OutboxProcessor.cs, src/Bootstrap.BuildingBlocks/Messaging/MessagingExtensions.cs, "src/Modules/*/Bootstrap.Modules.*/Persistence/**", "apps/web/src/shared/api/**", scripts/check-module-coupling.mjs, "scripts/coupling/**", scripts/verify.mjs, tests/Bootstrap.ArchitectureTests/ContextMapTests.cs, tests/Bootstrap.Modules.Todos.FunctionalTests/ModuleUserTests.cs, "tests/Bootstrap.Modules.*.FunctionalTests/ModuleUsers.cs", "tests/Bootstrap.Modules.*.FunctionalTests/ModuleDatabase.cs", tests/Bootstrap.UnitTests/TestDatabase.cs, "tests/Bootstrap.ChaosTests/**", ".editorconfig", Directory.Packages.props, license-policy.json]
modules: [Todos, Notifications, Flags]
tags: [persistence, postgresql, resilience, security, modules, outbox]
---

# PostgreSQL as the database, and what it brings that was made by hand

## Context

The repository started on SQL Server. Several pieces were written by hand around it, or carried a limit of its driver:

- The outbox claimed a message with `SELECT TOP (1) … WITH (UPDLOCK, READPAST, ROWLOCK)`, three table hints of SQL Server alone.
- A duplicate key was recognised by SqlClient's error numbers 2627 and 2601.
- The version of a list and of a flag was a `rowversion` column, eight bytes sent to the web in base64.
- The audit of the flags had to be read by its time, because SQL Server does not sort a Guid v7 by the time in it (commit 87e4d40).
- A frozen SQL Server (a paused container) held a request until the resume: Microsoft.Data.SqlClient 7.1.1 ignored both the token and the command timeout on an open connection. A test pinned that limit.
- The development image was 1.7 GB, x64 only, and needed `ACCEPT_EULA`. The SBOM listed two Microsoft licences as exceptions, for the native network layer of SqlClient and the Windows sign-in broker of MSAL that Aspire's SQL Server client brings.

This repository is not in production, so the move has no data to carry. It is meant to be copied, and PostgreSQL is open source, runs everywhere and is what most new projects pick.

## Decision

### The database

- **Aspire.Hosting.PostgreSQL in the AppHost.** One PostgreSQL container, `postgres`, at a fixed tag (`src/Bootstrap.AppHost/PostgresImage.cs`, `18.6`, the tag Aspire 17 uses), with a persistent lifetime and a data volume, and one database, `bootstrap`. `scripts/verify.mjs` starts the same image for the unit, functional and specification tests, with `max_connections=500` (each test class has its database and its pool) and without `fsync`, which a throwaway container does not need.
- **Npgsql.EntityFrameworkCore.PostgreSQL and Aspire.Npgsql.EntityFrameworkCore.PostgreSQL** in the modules. `EnrichNpgsqlDbContext` adds the traces (source `Npgsql`) and the metrics. Its health checks and its retries stay off, for the reasons below.
- **The names stay as they were: PascalCase, quoted.** The tables and columns keep the names EF Core gives them (`todos."Lists"`, `"ProcessedAt"`), and each module keeps its schema in lowercase. snake_case would make hand-written SQL easier to type, but it needs EFCore.NamingConventions, a package that follows EF Core's releases late, and the repository has little hand-written SQL: the outbox claim, which takes its column names from the EF model, and a few test queries. The names in the docs, the model and the tests stay the same.
- **One initial migration per module.** The old SQL Server migrations are gone. `InitialTodos`, `InitialNotifications` and `InitialFlags` create each schema as it is today. Todos' `Up` is longer than Sonar's 60 lines (S138), so `.editorconfig` turns S138 off for `**/Migrations/*.cs`, which is generated code. A repository in production would add a migration instead.
- **Types.** `nvarchar(n)` is `character varying(n)`, `nvarchar(max)` is `text`, `datetimeoffset` is `timestamp with time zone`, `uniqueidentifier` is `uuid`. Npgsql writes a `DateTimeOffset` only with offset zero: every one in the repository comes from `TimeProvider.GetUtcNow()`, so none has another. A `timestamp with time zone` keeps microseconds, not the 100 ns of `datetimeoffset`. The server's `TimeProvider` is `MicrosecondClock`, which cuts the time to the microsecond. An answer returns the completion time it saves, and a later read returns that time again. A scenario of `Lists.feature` checks it: an item completed twice keeps the time of its first completion.

### What PostgreSQL brings, in place of what was made by hand

- **The outbox claims with `FOR UPDATE SKIP LOCKED`.** `OutboxProcessor` reads the next message with `… ORDER BY "OccurredAt", "Id" LIMIT 1 FOR UPDATE OF m SKIP LOCKED`, and the earlier message of the same ordering key with a row comparison, `("OccurredAt", "Id") < (…)`. A message another dispatcher holds is skipped. A later message of the same key waits, because its earlier one is still unprocessed in the reader's snapshot until that dispatcher commits. The column names come from the EF model, quoted by `ISqlGenerationHelper`. `Two_dispatchers_at_once_publish_every_message_once_and_the_messages_of_an_item_in_order` passes on PostgreSQL as it did with the hints.
- **Partial indexes** instead of filtered ones: the same two indexes on the outbox, with `WHERE "ProcessedAt" IS NULL AND "FailedAt" IS NULL`.
- **A unique violation is SQLSTATE 23505** (`PostgresErrors.IsUniqueViolation`: a `PostgresException` whose `SqlState` is `PostgresErrorCodes.UniqueViolation`), the code the SQL standard gives it, instead of two driver numbers.
- **`xmin` instead of `rowversion`.** A list and a flag setting map a `uint` shadow property `Version` with `IsRowVersion()`, which Npgsql maps to the system column `xmin`: the id of the transaction that last wrote the row. There is no column to add or to keep, and `TouchChangedAggregates` still writes the root's row when only an item changed, so its `xmin` moves. The flags' entity tag is now that number (`"2001"`), not eight bytes in base64. If-Match, the 409 with `current` and the web, which sends back what it read, stay the same.
- **A Guid v7 sorts by time.** Npgsql sends a `Guid` in the RFC 9562 byte order, and PostgreSQL compares a `uuid` byte by byte. The ids `Guid.CreateVersion7` makes sort by their time. The audit test reads the flag's changes by `"Id"` again, and the last one is the latest. Changes made in the same millisecond have no order between them. The test makes its changes in separate requests.
- **`jsonb` for the outbox payload and the flags' audit.** `OutboxMessage.Payload` and `FlagChange.From` and `To` are `jsonb`. The database refuses a payload that is not JSON, and a payload can be queried by its fields: the tests look an item's events up with `"Payload"->>'itemId'` or `EF.Functions.JsonContains`, instead of `LIKE '%id%'`. The code still reads and writes them as strings. `jsonb` does not keep the text as written (keys are reordered, spaces added), which nothing here depends on: the dispatcher deserializes the payload, and a reader of the audit parses it. A poison message is now valid JSON that does not fit its event (`{"id":"not a guid"}`), since the database refuses the rest.

### Roles per module

This part replaces [module boundaries](2026-12-05-module-boundaries.md), whose other two parts stay as they were:

- **Coupling in the history, report only.** `node scripts/check-module-coupling.mjs` prints, for each module, the share of the first-parent commits of `main` that touch it and another module (`module-coupling`, tested in `loop-test`). There is no threshold yet: it comes once the history has a few dozen commits per module, and from then on it only tightens.
- **No module injects another module's `DbContext`** (`ContextMapTests.A_module_never_injects_another_modules_DbContext`).
- **One PostgreSQL role per module, with rights on its own schema only.** `ModuleConnection<TContext>` reads `ConnectionStrings:bootstrap`, the deploy connection that migrates and creates the roles, and `ConnectionStrings:bootstrap-<schema>`, the module's own role, which its `DbContext` uses at run time. `ModuleRole` creates the role with `LOGIN PASSWORD`, or resets its password, sets its `search_path` to its schema and its `statement_timeout`, and grants `USAGE` on the schema and `SELECT`, `INSERT`, `UPDATE` and `DELETE` on its tables. It grants neither `CREATE` nor a right on another schema. The names and the password go to the server as parameters, into settings local to one transaction, and a `DO` block written as a constant composes the statements there with `format('%I', …)` and `format('%L', …)`, which quote them. No SQL is built in C#.
- **`aspire start` runs each module on its role.** The AppHost appends `Username=bootstrap_<schema>;Password=…` to the database's connection string, from a generated password parameter per module (`todos-sql-password`, `notifications-sql-password`, `flags-sql-password`). Npgsql keeps the last `Username` and `Password` of a string, which a unit test proves on the same form.
- **The functional tests run each module on its role**, named after their test database. `ModuleUserTests` proves that the running `TodosDbContext` uses the Todos role, that each role reads its schema and is refused another module's tables with SQLSTATE 42501 for a `SELECT` and a `DELETE`, that a role cannot create a table in its own schema, and that its `statement_timeout` is set.

### The limits of a request

This part replaces [the request timeout and the SQL limits](2026-12-05-request-timeout-and-sql-limits.md). What did not depend on the database stays:

- **A request gets a timeout**, 10 s by default (`Http:RequestTimeoutSeconds`), with a 503 ProblemDetails `urn:bootstrap:timeout` and `Retry-After: 5`. An exception thrown after the timeout fired is reported as the timeout. An endpoint that needs longer opts out with `DisableRequestTimeout()`.
- **The web's `http` client gives up after 15 s**, so that the API's 503 arrives first, and a timeout or a network failure becomes an `ApiError` with status 0.

What changes:

- **A 5 s connect timeout and a 10 s command timeout** on every module's connection (`PostgresConnectionString.ConnectTimeoutSeconds` and `CommandTimeoutSeconds`, never higher than the connection string's own, and never 0, which Npgsql takes as no limit). A request against a stopped PostgreSQL ends within the request timeout plus one connect attempt, as before.
- **At most 2 retries, at most 2 s apart** (`PostgresRetries.Briefly`, in each module's `UseNpgsql`). `EnrichNpgsqlDbContext` would add 6, up to 30 s apart. Npgsql takes a refused or timed-out connection as transient, so with six retries one outbox poll against a stopped PostgreSQL was still retrying after 40 s, and the dispatcher hadn't logged its failure. With 2, a poll gives up within three connect attempts and 4 s, and a request still ends at its own timeout. `PostgresRetriesTests` counts the attempts. `NotificationsTests.While_PostgreSQL_is_stopped_the_dispatcher_keeps_running_and_a_pending_mail_goes_out_after_start` waits for two failed polls within 30 s each.
- **The same 10 s on the server**, as each role's `statement_timeout`. A statement whose client has disconnected stops too.
- **A frozen PostgreSQL is bounded.** Npgsql cancels a command by sending PostgreSQL a cancel request on a new connection, and after it gives up on that, it closes the connection and throws. Measured on macOS with Podman, against a paused container: a read with a 3 s token ended at 13 s, the token plus the connect timeout twice (the cancel request's connection, then its answer). A request to `/api/lists` ended at 40 s with Npgsql's default 30 s command timeout, because the feature gate reads a stored flag without a token (Microsoft.FeatureManagement passes none). With the 10 s command timeout it ended at 20 s, with its 503. `PostgresTests.While_PostgreSQL_is_paused_health_fails_fast_and_a_request_ends_by_the_command_timeout` pins that bound. The SqlClient limit, a request that waited until the resume, is gone.
- **No pool blocking to turn off.** SqlClient blocked a pool for up to a minute after a failed open (`PoolBlockingPeriod`). Npgsql has no such period.
- **One health check per database, outside the pool** (`PostgresHealthCheck`, named `bootstrap-postgres`), for the same reason as before: it opens a connection of its own (`Pooling=false`), which the connect timeout bounds, so `/health` answers 503 within the timeout while the database is frozen, and never reuses a pooled connection that the outbox dispatcher has open.

### Considered and left out

- **LISTEN/NOTIFY to wake the dispatcher.** A `NOTIFY` in the transaction that saves an outbox message would wake the dispatcher at once, instead of within the 1 s poll. It was left out. The poll stays as the safety net, because a notification sent while no one listens is lost, so it would add a second path, not replace one. The listener needs a connection of its own per module, outside the pool, that a stopped or frozen database breaks, and its reconnection is a new chaos case. A connection pooler in transaction mode, such as PgBouncer, does not support `LISTEN`. Nobody here waits on a mail by the second. It comes back when something needs an event within the second, such as a live refresh driven by events.
- **`INSERT … ON CONFLICT DO NOTHING` for the Idempotency-Key.** The claim of a key is an EF insert in the transaction that runs the request. On a duplicate the transaction is rolled back anyway, and the stored response is read. `ON CONFLICT` would save that rollback, and PostgreSQL's log line for the error, at the price of an insert written by hand that repeats the table's columns, beside the EF model. The due-date notices have nothing to conflict on: the notice is a date on the item, written under the list's version. The Notifications inbox finds a redelivered message before it sends anything.
- **snake_case names**, above.
- **Keycloak** uses its own development database, as before. It never used SQL Server.

## Consequences

- `git grep -i "sql server"` finds only the history: this decision and the decisions it supersedes.
- A module added later reads its connection through `PostgresConnectionString.From`, adds its database's check with `PostgresHealthCheck.AddTo`, gets its role from `ModuleConnection`, and a password parameter and a connection string in the AppHost.
- The deploy role needs `CREATEROLE`. The development `postgres` superuser has it; a production deploy role would need it, or a database administrator would create the roles ahead. The API still has the deploy credentials because it migrates on start. Moving the migrations into a deploy step is still left for later.
- Each module opens its own Npgsql pool, with the same limits.
- The SBOM has no Microsoft licence exception left for the database driver. Npgsql is under the PostgreSQL licence, a permissive one like BSD-2-Clause, which `license-policy.json` now allows.
- A flag's entity tag read before the move (base64) is refused as malformed: a 400, and the screen reads the flag again.
