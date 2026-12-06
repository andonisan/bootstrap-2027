---
id: notifications-under-chaos
title: "Notifications under chaos: a send timeout, poison messages and a retention for processed rows"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-chaos, test-unit, mutation-api]
scope: ["src/Bootstrap.BuildingBlocks/Messaging/**", src/Modules/Notifications/Bootstrap.Modules.Notifications/Mail/SmtpMailSender.cs, tests/Bootstrap.ChaosTests/NotificationsTests.cs, docs/chaos.md]
modules: [Notifications]
tags: [messaging, chaos, resilience]
---

# Notifications under chaos: a send timeout, poison messages and a retention for processed rows

## Context

Milestone 4 broke the API and the database on purpose. Once Notifications was merged, the milestone 4 integration note listed four more cases: Mailpit down, the database stopped while the outbox dispatcher runs, a message that always fails, and the connect timeout of the Notifications `DbContext`. Running them showed three gaps. `SmtpClient.SendMailAsync` has no timeout of its own (`SmtpClient.Timeout` only bounds the synchronous `Send`), so with Mailpit paused, the dispatcher waited on one send, and every message behind it waited too, until the resume. A message whose payload doesn't read as its event type was retried eight times over about eight minutes, though no retry can fix it. And processed outbox and inbox rows were kept forever.

## Decision

- **A send gives up after `Notifications:SendTimeout`**, 10 s by default. `SmtpMailSender` cancels the send when it runs out and throws a `TimeoutException`, which the outbox records as a failed attempt and retries. A send cancelled by the host stopping stays a cancellation.
- **Transient failures are retried, poison messages are given up at once.** The publisher reads the payload before it calls a handler. A payload that doesn't read as the event type (a `JsonException`, a `NotSupportedException`, or `null`) is a `PoisonMessageException`. The outbox processor marks it failed on that first attempt (`OutboxMessage.MarkPoisoned`) and logs it at Error. Anything else a handler throws, such as a timeout, an `SmtpException` or a `SqlException`, may pass, so it keeps the doubling wait and the maximum of attempts. An event type nobody subscribes to is still not an error.
- **Processed rows are deleted after `MessageRetention:Retention`**, 7 days by default. `MessageRetention<TContext>`, a hosted service, deletes the processed outbox rows and the inbox rows older than that, at start and then every `MessageRetention:PurgeInterval` (an hour), in batches of `MessageRetention:BatchSize` (500). `AddOutbox<TContext>()` registers it, and a consuming module adds it with `AddMessageRetention<TContext>()`, as Notifications does. Failed rows stay for a person to look at. The outbox retries a message for about 8 minutes with the defaults, and its inbox row is needed only until then, well within a week.
- **Each case has its test against the AppHost** in `tests/Bootstrap.ChaosTests/NotificationsTests.cs`, and its row in `docs/chaos.md`. The Mailpit container has the pause and resume commands, like PostgreSQL.

## Consequences

- With the defaults, a frozen Mailpit costs each due message 10 s per attempt, one message after another. With 10 messages due at once, the last one is retried 100 s later, and none is lost.
- A handler that throws on every attempt for a reason other than its payload, such as a bug in it, still takes its eight attempts before it is given up. Telling a bug from a passing failure would need a list of exception types, and that list would drift.
- The purge reads the rows to delete and deletes them through EF Core, so it runs on the unit tests' in-memory provider too. No index covers `ProcessedAt`, so it scans the table once an hour. When the tables grow, an index on `ProcessedAt` and `ExecuteDeleteAsync` are the fix.
- A deleted inbox row can't stop a redelivery of its message. Only a person replaying an old message by hand could cause one, and then the mail would go out again.
