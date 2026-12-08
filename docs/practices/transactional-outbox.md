---
id: transactional-outbox
title: "Modules talk through a transactional outbox"
decisions: [outbox-in-process]
rules: []
steps: [test-unit, test-functional, test-architecture, mutation-api]
---

# Modules talk through a transactional outbox

## Essence

Each module stores a change and the events about it in one transaction. Then a dispatcher reads the stored events and hands them to the modules that listen.

## The problem it solves here

Notifications mails a person when an item changes in Todos. An event written after the change commits can be lost in a crash. An event published before the commit can announce a change that rolled back. Here `TodosDbContext` maps the domain events to integration events and adds them as `OutboxMessage` rows in the same `SaveChanges`.

## Sketch

```text
SaveChanges: todos.Lists + todos.OutboxMessages   (one transaction)
OutboxDispatcher: claim the oldest due message no earlier one of its item holds back
                  -> publish in process -> retry with a doubling wait -> mark failed after 8 attempts
```

The outbox is [`OutboxProcessor.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/OutboxProcessor.cs) and [`OutboxDispatcher.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/OutboxDispatcher.cs), with the inbox in [`InboxMessage.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/InboxMessage.cs).

## The cost

The outbox table grows, and processed rows are deleted after a week. Keeping the order of one item's events costs a correlated query per message, and the later messages of an item wait while one of its messages is in a backoff. Delivery is at least once, so each consumer is idempotent (see [idempotent consumers](idempotent-consumers.md)). Each message is claimed under a row lock that another dispatcher skips. Its transaction is open for as long as the publish takes.

## The signal that it is missing

A module calling another module's service in the same request. A message published to a broker inside a database transaction, or after it with no retry.

## When not to apply it

When a consumer runs in another process, when one module's load has to be absorbed apart from the API, or when the polls of several replicas on one table cost too much. Then the outbox is unchanged, and a broker takes the place of the in-process publisher.

## What enforces it

- The outbox, the inbox and the dispatcher are tested against PostgreSQL in `test-unit`, and end to end in `test-functional`.
- `test-architecture` keeps modules from referencing each other's internals.
- `mutation-api` mutates the messaging code (`stryker-messaging.json`), with a break threshold of 95.

## Where it comes from

Chris Richardson, ["Pattern: Transactional outbox"](https://microservices.io/patterns/data/transactional-outbox.html), which asks the relay to publish in the order the events occurred. Martin Kleppmann, *Designing Data-Intensive Applications*, on ordering by key. Anton Martyniuk, ["Distributed locking in .NET"](https://antondevtips.com/blog/distributed-locking-in-dotnet), and Oskar Dudycz, ["Distributed locking: a practical guide"](https://event-driven.io/en/distributed-locking-a-practical-guide/), for the lock on the claim. Oskar Dudycz, ["Outbox, inbox patterns and delivery guarantees explained"](https://event-driven.io/en/outbox_inbox_patterns_and_delivery_guarantees_explained/).

## Decision

[Modules talk through a transactional outbox, dispatched in process](../decisions/2026-12-05-outbox-in-process.md).
