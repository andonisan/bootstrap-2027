---
id: idempotency-key
title: "An Idempotency-Key makes a retried POST safe"
decisions: [idempotency-key-on-creating-posts]
rules: [CQS013]
steps: [api-build, test-analyzers, test-functional, test-chaos, model]
---

# An Idempotency-Key makes a retried POST safe

## Essence

A client sends a key of its own with a request that creates something. The server stores the key and the response with the change, in one transaction, and answers a retry with that key from what it stored.

## The problem it solves here

A person adds "Book the van" assigned to Ana, and the answer is lost on the way back. The web retries. Without a key there are two items and Ana gets two mails. With `Idempotency-Key`, the retry gets the first `201` again and nothing runs twice.

## Sketch

```http
POST /api/lists/{listId}/items
Idempotency-Key: 5f0c…

201 Created                       (the first time)
201 Created, Idempotent-Replayed: true   (a retry with the same body)
422 urn:bootstrap:idempotency-key-reused (the same key with another body)
```

The filter is [`IdempotencyExtensions.cs`](../../src/Bootstrap.BuildingBlocks/Http/IdempotencyExtensions.cs). [`CreateList.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/Lists/UseCases/CreateList.cs) and [`AddItem.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/Items/UseCases/AddItem.cs) use it.

## The cost

A table per module, a transaction per keyed request, and a response stored as text. The client has to keep the key until it gets an answer.

## The signal that it is missing

Duplicates in the data after a timeout or a double click, and retries turned off on POSTs "because they are not safe".

## When not to apply it

On a PUT or an action that leaves the same state when it runs twice, the key doesn't add anything.

## What enforces it

- CQS013 fails `api-build` on a route mapped in a use case that answers `201 Created` without `WithIdempotencyKey` in its chain. Its tests are in `UseCaseRulesTests`, in `test-analyzers`.
- `test-functional` runs `IdempotencyTests`: a retry, another body, a failed command, two people with one key and five duplicates at once.
- `test-chaos` sends the same request twice, at once, against the app that Aspire starts with PostgreSQL and Mailpit.
- `model` fails when `docs/contracts/openapi.json` lacks the header on the two endpoints.

## Where it comes from

Milan Jovanović, ["Idempotent REST APIs in ASP.NET Core"](https://www.milanjovanovic.tech/blog/implementing-idempotent-rest-apis-in-aspnetcore) and ["When your use case half succeeds"](https://www.milanjovanovic.tech/blog/when-your-use-case-half-succeeds-designing-for-partial-failure-in-dotnet). Oskar Dudycz, ["Idempotent command handling"](https://event-driven.io/en/idempotent_command_handling/).

## Decision

[An Idempotency-Key on the POSTs that create, stored in the command's transaction](../decisions/2026-12-06-idempotency-key-on-creating-posts.md).
