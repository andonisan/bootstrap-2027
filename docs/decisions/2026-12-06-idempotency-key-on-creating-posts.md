---
id: idempotency-key-on-creating-posts
title: "An Idempotency-Key on the POSTs that create, stored in the command's transaction"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [api-build, test-analyzers, test-functional, test-chaos, model]
scope: [src/Bootstrap.BuildingBlocks/Http/IdempotencyExtensions.cs, src/Bootstrap.BuildingBlocks/Http/IdempotentRequest.cs, src/Bootstrap.BuildingBlocks/Persistence/PostgresErrors.cs, src/Modules/Todos/Bootstrap.Modules.Todos/Features/Lists/UseCases/CreateList.cs, src/Modules/Todos/Bootstrap.Modules.Todos/Features/Items/UseCases/AddItem.cs, src/Bootstrap.Server/ApiContract.cs]
modules: [Todos]
tags: [api, resilience]
---

# An Idempotency-Key on the POSTs that create, stored in the command's transaction

## Context

`POST /api/lists` and `POST /api/lists/{listId}/items` create something new each time. A client that loses the answer (a timeout, a dropped connection, the 503 of the request timeout) can't tell whether the list exists, and a retry creates a second one. An item added twice with an assignee sends two "assigned to you" mails. The PUTs and the action POSTs (`complete`, `reopen`) already leave the same state when they run twice, and these two creating POSTs are the ones left.

## Decision

- **The `Idempotency-Key` header** of the IETF draft (draft-ietf-httpapi-idempotency-key-header) on the two creating POSTs, optional. Without it the endpoint runs as before.
- **An endpoint filter.** `WithIdempotencyKey<TContext, TRequest>()` in `Bootstrap.BuildingBlocks.Http` replays an HTTP response: its status, its `Location` and its body. A use-case decorator sees only the command and its `Result`, never the HTTP response.
- **Stored in the command's transaction.** The filter opens a transaction on the module's `DbContext` (the same instance the handler saves with), inserts the key first, runs the endpoint, stores the response and commits. The list, its outbox rows and the key commit together, or none of them. A failed command (400, 404, 409, 422) rolls the key back, and the client can retry with the same key.
- **One row per caller and key** in the module's schema (`todos.IdempotentRequests`), with a SHA-256 fingerprint of the method, the path and the request body.
- **The answers.** The same key and body get the stored response, with `Idempotent-Replayed: true`, and the command doesn't run. The same key with another body is a 422 ProblemDetails, type `urn:bootstrap:idempotency-key-reused`. A key longer than 100 characters, or two of them, is a 400. When a duplicate arrives while the first request runs, it waits on the first one's row, and after its commit it gets the stored response.
- **A rule keeps it on the next creating endpoint.** CQS013 fails the build when a route mapped in a use case answers `201 Created` without `WithIdempotencyKey` in its chain.
- **In the contract.** An operation transformer in `ApiContract` adds the header to each endpoint with `IdempotencyKeyMetadata`, so `docs/contracts/openapi.json` documents it.

## Consequences

- A creating POST with the header costs a transaction, an insert and an update more.
- The filter reads the `Location` of a result by reflection, because `Created<T>` and `Accepted<T>` each keep it on a property of their own.
- The rows are not deleted yet. A purge after the retention, as `MessageRetention` does for the outbox, is the next step when the table grows.
- The duplicate-key check reads SQLSTATE 23505, a unique violation, in `PostgresErrors.IsUniqueViolation`, the one place to change for another database. It read the driver's own error numbers before [PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md).
- `IdempotencyTests` in the Todos functional tests and `DuplicateRequestTests.A_duplicated_request_creates_one_item_and_sends_one_mail` in the chaos tests prove it.
- After Milan Jovanović (his posts on idempotent REST APIs in ASP.NET Core and on use cases that half succeed) and Oskar Dudycz ("Idempotent command handling").
