---
id: request-timeout-and-sql-limits
title: "A request timeout, a short SQL connect timeout, and the limit of a frozen SQL Server"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: postgresql-instead-of-sql-server
enforced-by: [test-unit, test-chaos, web-test]
scope: ["src/Bootstrap.BuildingBlocks/Http/**", "src/Bootstrap.BuildingBlocks/Persistence/**", "apps/web/src/shared/api/**"]
modules: []
tags: [resilience, sql]
---

# A request timeout, a short SQL connect timeout, and the limit of a frozen SQL Server

Superseded by [PostgreSQL instead of SQL Server, and what it brings that was made by hand](2026-12-06-postgresql-instead-of-sql-server.md): the request timeout, the exception reported as the timeout and the web's 15 s stay, and the new decision says so. The connect timeout, the pool and the health check are PostgreSQL's now, and the limit of a frozen database is gone.

## Context

The chaos cases (`docs/chaos.md`) showed three bad behaviors. A request against a stopped SQL Server took 30 s and ended in a 500: the pool's login is not cancellable, and EF Core's retry tried twice with the default 15 s connect timeout. A request that hung had no upper bound at all. And the web's `fetch` had no timeout, so a page could show "Loading…" for as long as the API did not answer.

## Decision

- **A request gets a timeout**, whatever its endpoint, with ASP.NET Core's request timeouts middleware: 10 s by default (`Http:RequestTimeoutSeconds`). A timed-out request gets a 503 ProblemDetails, type `urn:bootstrap:timeout`, with `Retry-After: 5`. 503 rather than the middleware's default 504, because the server itself is the one that gave up, and the client may retry.
- **An exception thrown after the timeout fired is reported as the timeout.** SqlClient throws its own `SqlException` when a login is cut short, not an `OperationCanceledException`. The timeouts middleware would not see it, and the person would get a 500. A step right inside the middleware turns any exception that comes after the timeout into the cancellation the middleware answers. The original exception stays as the inner exception in the warning it logs.
- **A module's connection has a 5 s connect timeout** (`SqlServerConnectionString.ConnectTimeoutSeconds` in `Bootstrap.BuildingBlocks.Persistence`, never higher than the connection string's own). With it, a request against a stopped SQL Server ends within the request timeout plus one connect attempt. Todos and Notifications read the `bootstrap` connection through `SqlServerConnectionString.From`, so they get the same string and share one SqlClient pool.
- **The pool never blocks** (`PoolBlockingPeriod=NeverBlock`). By default, after a failed open SqlClient fails every open on that pool for 5 s, doubling up to a minute, with the same error and without trying. Once the outbox dispatcher polled the database every second, a stopped SQL Server kept the pool blocked: requests failed at once with a 500 instead of the 503 at the timeout, and the API was still unhealthy after SQL Server was back. The same blocking made the functional tests fail: the test fixture's failed open of a database that did not exist yet blocked the pool that Notifications used, so Notifications saw the database as missing and tried to create it again.
- **One health check per database, outside the pool** (`SqlServerHealthCheck`, named `bootstrap-sql`), instead of the DbContext checks of the Aspire integration, which each module would add. It logs in on a connection of its own (`Pooling=false`), so it never reuses a pooled connection that a frozen SQL Server would hold forever. The outbox dispatcher keeps a connection in the pool, and the DbContext checks picked it up.
- **The web's `http` client gives up after 15 s**, longer than the API's 10 s so that the API's 503 arrives first when the API is up. A timeout or a network failure becomes an `ApiError` with status 0, and the pages show their error state.

## Consequences

- A frozen SQL Server (a paused container, a hung VM) is not bounded on the server. Microsoft.Data.SqlClient 7.1.1 ignores both the cancellation token and the command timeout for a read on an open connection when the server keeps the connection but never answers. Measured on macOS with Podman: still waiting after 25 s with a 2 s token and a 3 s command timeout. The request waits until the server answers again, then gets the 503. The health check logs in on a new connection, outside the pool, which the connect timeout bounds, so `/health` fails within the timeout and the dashboard shows the API unhealthy. A test pins the limit, so a SqlClient that fixes it shows up as a failing test.
- The other ways out of that limit were rejected. Answering the request while the read is still running would leave a pooled `DbContext` and the request's `HttpContext` in use after the request ends. Turning off connection pooling would make every request log in.
- An endpoint can't run longer than 10 s. One that needs to, such as a large export, has to opt out with `DisableRequestTimeout()` or its own policy.
- A module added later reads its connection through `SqlServerConnectionString.From` and adds its database's check with `SqlServerHealthCheck.AddTo`, as Todos and Notifications do.
