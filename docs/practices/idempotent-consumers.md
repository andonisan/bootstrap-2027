---
id: idempotent-consumers
title: "Consumers are idempotent"
decisions: [outbox-in-process, notifications-under-chaos]
rules: []
steps: [test-unit, specs, test-chaos]
---

# Consumers are idempotent

## Essence

Each handler of an integration event records what it handled, keyed by message id and handler name. A message that arrives again finds its record and does nothing.

## The problem it solves here

The outbox delivers at least once. After a crash between sending a mail and saving the attempt, the next attempt sends the mail again. Without a record, a retry after a timeout mails the assignee twice. `NotifyAssignee` saves its inbox row after the mail, so a mail can go out twice after a crash, and never zero times.

## Sketch

```text
InboxMessages (MessageId, Handler)   -- a row per message and handler
handler: row exists? -> return | send mail -> save row
```

The inbox is [`InboxMessage.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/InboxMessage.cs), and the handler is [`NotifyAssignee.cs`](../../src/Modules/Notifications/Bootstrap.Modules.Notifications/Handlers/NotifyAssignee.cs).

## The cost

A table per consuming module, and its rows are deleted after a week. A deleted row cannot stop a replay by hand of an old message.

## The signal that it is missing

Duplicate mails after a restart. A handler that assumes it runs once.

## When not to apply it

When the handler's effect is idempotent by nature, such as setting a value to what the event says, the record doesn't add anything.

## What enforces it

- The inbox tests in `test-unit`, against SQL Server.
- The scenario "an event that arrives twice sends one mail" in `specs`.
- The Notifications cases of `test-chaos`, with Mailpit paused and SQL Server stopped.

## Where it comes from

Chris Richardson, ["Pattern: Idempotent Consumer"](https://microservices.io/patterns/communication-style/idempotent-consumer.html). Milan Jovanović, ["The idempotent consumer pattern in .NET"](https://www.milanjovanovic.tech/blog/the-idempotent-consumer-pattern-in-dotnet-and-why-you-need-it).

## Decision

[Modules talk through a transactional outbox, dispatched in process](../decisions/2026-12-05-outbox-in-process.md), and [notifications under chaos](../decisions/2026-12-05-notifications-under-chaos.md).
