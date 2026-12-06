---
id: a-deadline-for-every-request
title: "Each request has a deadline"
decisions: [request-timeout-and-sql-limits]
rules: []
steps: [test-unit, test-chaos, web-test]
---

# Each request has a deadline

## Essence

The API gives up on a request after 10 seconds and answers 503 with `Retry-After`. The connection to SQL Server gives up after 5. The web gives up after 15. The API's answer arrives first.

## The problem it solves here

A request against a stopped SQL Server took 30 seconds and ended in a 500, because EF Core retried twice with the default 15-second connect timeout. A request that hung had no upper bound, and the web showed "Loading…" for as long as the API did not answer. A failed open also blocked the SqlClient pool for up to a minute after SQL Server came back.

## Sketch

```text
web fetch 15 s  >  API request 10 s -> 503 urn:bootstrap:timeout  >  SQL connect 5 s, PoolBlockingPeriod=NeverBlock
```

The timeout is set in [`RequestTimeoutExtensions.cs`](../../src/Bootstrap.BuildingBlocks/Http/RequestTimeoutExtensions.cs), the connection string in [`SqlServerConnectionString.cs`](../../src/Bootstrap.BuildingBlocks/Persistence/SqlServerConnectionString.cs), and the web's in [`http.ts`](../../apps/web/src/shared/api/http.ts).

## The cost

An endpoint that needs longer, such as a large export, opts out with `DisableRequestTimeout()`. On an open connection, a frozen SQL Server is still unbounded, because SqlClient ignores the token there. A test pins that limit.

## The signal that it is missing

Requests that hang for minutes. A spinner with no end. A 500 for a dependency that is down, where a 503 would tell the client to retry.

## When not to apply it

For a long-running job, a request is the wrong vehicle. Start it, answer 202, and let the client poll.

## What enforces it

- `test-unit` checks the timeout, its 503 and the exception turned into the timeout.
- `test-chaos` stops and freezes SQL Server and measures the answer.
- `web-test` checks that the web's client gives up and shows its error state.

## Where it comes from

Milan Jovanović, ["Your ASP.NET Core endpoints don't have a timeout"](https://www.milanjovanovic.tech/blog/your-aspnetcore-endpoints-dont-have-a-timeout). Michael Nygard, [*Release It!*](https://pragprog.com/titles/mnee2/release-it-second-edition/), timeouts and fail fast.

## Decision

[A request timeout, a short SQL connect timeout, and the limit of a frozen SQL Server](../decisions/2026-12-05-request-timeout-and-sql-limits.md).
