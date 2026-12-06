---
id: outbox-in-process
title: "Modules talk through a transactional outbox, dispatched in process"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-unit, test-functional, test-architecture, test-analyzers, mutation-api]
scope: ["src/Bootstrap.BuildingBlocks/Messaging/**", "src/Bootstrap.BuildingBlocks/Domain/**", "src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/**", "src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/**", "src/Modules/Notifications/Bootstrap.Modules.Notifications/Handlers/**"]
modules: [Todos, Notifications]
tags: [messaging, modules]
---

# Modules talk through a transactional outbox, dispatched in process

## Context

Milestone 2 adds the Notifications module, which mails a person when a task changes in Todos. AGENTS.md says modules talk through events, and that neither module may reference the other's internals. The change in Todos and the event about it are stored together or not at all. An event written after the change commits can be lost in a crash, and an event published before it can announce a change that rolled back.

The app is one process with one database. MassTransit and Wolverine both include an outbox, and both bring a model of their own (consumers, sagas, transports, licences or code generation) that this app would use a tenth of.

## Decision

- **A transactional outbox per publishing module.** An aggregate root raises domain events (`AggregateRoot.Raise` in `Bootstrap.BuildingBlocks.Domain`). `TodosDbContext` overrides `SaveChanges` to map them to integration events and add them as `OutboxMessage` rows (`todos.OutboxMessages`), so one `SaveChanges` stores the change and its events in one transaction.
- **Two events, the ones that lead to a mail.** `Assignment` (an item gets an assignee, when added with one or when the assignee changes to someone else) and `Completion` (an open item is completed). They live in `Bootstrap.Modules.Todos.Contracts`, the only Todos project Notifications references. "Due soon" and "overdue" are not events: nothing changes in the data when a date passes, so they need a scheduled job, which is out of this milestone.
- **A small dispatcher of our own.** `OutboxDispatcher<TContext>` is a hosted service in BuildingBlocks. It polls the outbox once a second, publishes the oldest due messages in batches of 20, and records each attempt. A failure doubles the wait before the next attempt (2 seconds, then 4, up to 5 minutes), and after 8 attempts the message is marked failed with its last error and left for a person to look at. A payload that doesn't read as its event type is marked failed on its first attempt, since no retry can fix it. `Outbox` in the configuration sets all of it. Processed rows are deleted after a week. [Notifications under chaos](2026-12-05-notifications-under-chaos.md) says why and how.
- **In order per item.** An integration event has the key of the thing whose events must arrive in order, its ordering key (`IIntegrationEvent.OrderingKey`, implemented explicitly so it is not part of the payload). `Assignment` and `Completion` use their `ItemId`. The outbox row stores it, and the dispatcher claims one message at a time: the oldest due one whose key has no earlier message still pending. The later messages of an item wait for its message in a backoff, and the other items go on. A message given up doesn't hold its item back: it waits for a person, and its item goes on without it. Without this, a failed `Assignment` retried after a `Completion` of the same item would mail "assigned to you" after "done". The key is the item, narrower than the `TodoList` aggregate, because each mail is about one item: a stuck item does not hold up its whole list. Order by key was chosen over writing down that order is not kept: Notifications would have to compare each event with the last one it handled per item, and it doesn't keep that state. Added on 2026-12-06, after Chris Richardson ("Pattern: Transactional outbox") and Martin Kleppmann (*Designing Data-Intensive Applications*, chapter 11, on ordering by partition key).
- **In-process publishing.** `IntegrationEventPublisher` deserializes the payload and runs every handler registered for the event type, each in its own DI scope. An event nobody handles is not an error.
- **Idempotent consumers.** Each handler records what it handled in its module's `InboxMessages` table, keyed by message id and handler name, and a redelivered message finds its row and does nothing. Notifications sends the mail first and saves the inbox row after it, so a crash between the two sends the mail again on the next attempt: delivery is at least once, never zero.
- **In process, without a broker.** In one process, publishing is a method call and the database is the queue. A broker becomes necessary when a consumer runs in another process or service, when one module's load has to be absorbed apart from the API, or when several replicas of the server dispatch the same outbox, which this dispatcher does not coordinate. Then the outbox stays, and the dispatcher publishes to the broker instead of in process.

## Consequences

- The outbox, inbox and dispatcher are about 350 lines in `src/Bootstrap.BuildingBlocks/`, tested against SQL Server in the unit tests, each test class on a database of its own that Respawn empties before each test, and in the functional tests (until 2026-12-06 the unit tests ran on EF Core InMemory, and [use cases behind decorators](2026-12-06-use-cases-behind-decorators.md) says why they left it). Stryker.NET mutates them (`stryker-messaging.json`): of 136 mutants, 107 are killed and 29 time out, which Stryker counts as detected, for a score of 100% (counted on SQL Server on 2026-12-06, where a mutant that loops waits on the database and times out more often than it did on InMemory). The Notifications domain and handler (`stryker-notifications.json`) score 100% too: of 42 mutants, 35 are killed and 7 time out. The break threshold of both is 95, as for Todos.
- `Item.AssignTo` now takes the time, like `Complete`, because the event records when it happened.
- An outbox row stores its event's full type name, and the publisher looks up the handlers by that name. Renaming an integration event needs a migration that renames the rows already in the outbox, or a row written before the rename and not yet delivered goes to no one: `RenameIntegrationEventTypes` did it when `TodoItemAssigned` and `TodoItemCompleted` took the glossary's names, `Assignment` and `Completion`.
- Ordering costs a correlated `NOT EXISTS` on the outbox per claim, served by a filtered index on `(OrderingKey, OccurredAt)`. An item with many pending messages goes out one message per claim, which a batch of 20 claims absorbs. `OutboxProcessorTests` proves the order against SQL Server, with a backoff and with a message given up.
- With more than one server replica, two dispatchers could pick the same message. The inbox stops the second mail, but not every double delivery. A lock (`UPDLOCK, READPAST`) or a lease column is the fix when the app scales out.
- Milestone 3 measures the outbox lag and the failed messages, and milestone 4 breaks Mailpit and the dispatcher on purpose. Both read these tables.
