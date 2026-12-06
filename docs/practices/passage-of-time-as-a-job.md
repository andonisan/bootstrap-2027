---
id: passage-of-time-as-a-job
title: "The passage of time is a job that raises events, once each"
decisions: [due-date-notices-from-a-job]
rules: [RS0030]
steps: [test-unit, mutation-api, model]
---

# The passage of time is a job that raises events, once each

## Essence

When something should happen because a date passed, a job on the clock calls the aggregate, and the aggregate raises the event and records that it did.

## The problem it solves here

Ana's item "Pay the rent" is due tomorrow. Nobody touches the list, so no request runs and no event is raised. `DueDateNotices` looks once a minute, `TodoList.NoticeDueDates` raises `ItemDueSoon`, and the item keeps the due date it was told about, so Ana gets one "Due soon:" mail, not one a minute.

## Sketch

```text
every minute (TimeProvider): lists with an open item owed a notice
  -> list.NoticeDueDates(now) -> ItemDueSoon / ItemOverdue, once per due date
  -> SaveChanges: the item, and the notice in the outbox, in one transaction
```

The job is [`DueDateNotices.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/DueDateNotices.cs), and the rule is in [`Item.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Item.cs).

## The cost

A column per kind of notice on the item, a query a minute, and a delay of up to a minute plus the outbox's poll.

## The signal that it is missing

Reminders sent from a cron script that reads the tables, mails sent twice after a restart, or a `DateTime.Now` in a loop.

## When not to apply it

A scheduler that wakes at the date is cheaper than polling when the date is far and exact timing matters, and a report on demand is enough for a reminder that doesn't need a record.

## What enforces it

- `RS0030` bans the system clock and `Task.Delay` without a `TimeProvider`, so the job's time is the one a test moves.
- `test-unit` runs `DueDateNoticeTests` and `DueDateNoticesJobTests` against PostgreSQL with a `FakeTimeProvider`, and `NotifyAssigneeTests` for the mails.
- `mutation-api` mutates the Todos and Notifications domains, with a break threshold of 95.
- `model` keeps the two events in `docs/contracts/asyncapi.json`.

## Where it comes from

Oskar Dudycz, ["To-do list and passage of time patterns combined"](https://event-driven.io/en/to_do_list_and_passage_of_time_patterns_combined/).

## Decision

[Due-soon and overdue notices come from a job on a TimeProvider, once per due date](../decisions/2026-12-06-due-date-notices-from-a-job.md).
