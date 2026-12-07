---
id: a-deadline-for-every-request
title: "Each request has a deadline"
decisions: [postgresql-instead-of-sql-server]
rules: [noRestrictedGlobals]
steps: [test-unit, test-chaos, web-lint, web-test]
---

# Each request has a deadline

## Essence

The API gives up on a request after 10 seconds and answers 503 with `Retry-After`. The connection to PostgreSQL gives up after 5, and a command after 10. The web gives up after 15. The API's answer arrives first.

## The problem it solves here

A request against a stopped database took 30 seconds and ended in a 500, because EF Core retried with the default connect timeout. A request that hung had no upper bound, and the web showed "Loading…" for as long as the API did not answer. Against a frozen PostgreSQL, a query without a token waited for Npgsql's default 30-second command timeout.

## Sketch

```text
web fetch 15 s  >  API request 10 s -> 503 urn:bootstrap:timeout  >  PostgreSQL connect 5 s, command 10 s, statement_timeout 10 s
```

The timeout is set in [`RequestTimeoutExtensions.cs`](../../src/Bootstrap.BuildingBlocks/Http/RequestTimeoutExtensions.cs), the connection string in [`PostgresConnectionString.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/PostgresConnectionString.cs), and the web's in [`http.ts`](../../apps/web/src/shared/api/http.ts).

## The cost

An endpoint that needs longer, such as a large export, opts out with `DisableRequestTimeout()`. Against a frozen PostgreSQL a request ends at about 20 seconds, not 10: Npgsql's cancel request needs a connection of its own, which the connect timeout bounds. A test pins that bound.

## The signal that it is missing

Requests that hang for minutes. A spinner with no end. A 500 for a dependency that is down, where a 503 would tell the client to retry.

## When not to apply it

For a long-running job, a request is the wrong vehicle. Start it, answer 202, and let the client poll.

## What enforces it

- `test-unit` checks the timeout, its 503 and the exception turned into the timeout.
- `test-chaos` stops and freezes PostgreSQL and measures the answer.
- `web-test` checks that the web's client gives up and shows its error state.
- Biome's `noRestrictedGlobals` fails `web-lint` on a `fetch` outside `src/shared/api/http.ts`, so no request of the web skips its deadline.

## Where it comes from

Milan Jovanović, ["Your ASP.NET Core endpoints don't have a timeout"](https://www.milanjovanovic.tech/blog/your-aspnetcore-endpoints-dont-have-a-timeout). Michael Nygard, [*Release It!*](https://pragprog.com/titles/mnee2/release-it-second-edition/), timeouts and fail fast.

## Decision

[PostgreSQL, and what it brings that was made by hand](../decisions/2026-12-06-postgresql-instead-of-sql-server.md).
