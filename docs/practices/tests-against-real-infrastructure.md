---
id: tests-against-real-infrastructure
title: "Tests run against the real database and mail server"
decisions: [use-cases-behind-decorators, mail-through-mailpit]
rules: []
steps: [test-unit, test-functional, specs, nuget, loop-test]
---

# Tests run against the real database and mail server

## Essence

Tests that need a database run against PostgreSQL in a container, emptied between tests, and tests that need mail read it from Mailpit. No test mocks a `DbContext` or an SMTP client.

## The problem it solves here

The outbox, inbox and dispatcher tests ran on EF Core InMemory, which lacks transactions, row versions and SQL. A test could pass there and fail on a real database. Now `TestDatabase` gives each test class its own database on one container, and Respawn empties it before each test. The Notifications tests call the API and read what arrived through Mailpit's HTTP API.

## Sketch

[`TestDatabase.cs`](../../tests/Bootstrap.UnitTests/TestDatabase.cs) creates the tables from the context's model once and empties them with Respawn. The functional tests empty the modules' schemas the same way before the run. The schemas, the roles and `__EFMigrationsHistory` stay. The server starts without creating them again.

## The cost

The unit tests need a container runtime, and the step takes about 30 seconds more to start PostgreSQL. A laptop without Docker or Podman prints SKIP, and CI fails on it.

## The signal that it is missing

Tests that pass while the app fails on a constraint, a transaction or a concurrency token. A mock that returns what the test author expected the database to return.

## When not to apply it

For pure domain logic, a plain unit test is faster and says more. The database is for the code that talks to it.

## What enforces it

- `test-unit` starts one PostgreSQL container for the database tests. `test-functional` and `specs` start PostgreSQL and Mailpit.
- `nuget` fails when `Directory.Packages.props` names a stand-in database, EF Core InMemory or Sqlite, so a test cannot fall back to one (`scripts/check-nuget.mjs`, with its cases in `loop-test`).

## Where it comes from

Jimmy Bogard, ["Avoid in-memory databases for tests"](https://www.jimmybogard.com/avoid-in-memory-databases-for-tests/) and ["How Respawn works"](https://www.jimmybogard.com/how-respawn-works/).

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md), and [mail through Mailpit](../decisions/2026-12-05-mail-through-mailpit.md).
