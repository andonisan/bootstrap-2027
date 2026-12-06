---
id: due-date-notices-from-a-job
title: "Due-soon and overdue notices come from a job on a TimeProvider, once per due date"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [test-unit, mutation-api, model]
scope: [src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/DueDateNotices.cs, src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Item.cs, src/Modules/Todos/Bootstrap.Modules.Todos/Domain/TodoList.cs, src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/DueSoonNotice.cs, src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/OverdueNotice.cs, src/Modules/Notifications/Bootstrap.Modules.Notifications/Handlers/NotifyAssignee.cs]
modules: [Todos, Notifications]
tags: [messaging, modules]
---

# Due-soon and overdue notices come from a job on a TimeProvider, once per due date

## Context

Assignees are mailed about an item before its due date and after it passes. The data stays the same when a day passes, so no request raises an event for it, and a job has to read the clock. The outbox decision left this out of its first milestone.

## Decision

- **A hosted job in Todos,** `DueDateNotices`. Once a minute, on the injected `TimeProvider` (`Task.Delay(Interval, clock, …)`, as RS0030 asks), it loads up to 50 lists with an open item owed a notice, lets each list raise its notices and saves.
- **The rule is in the domain.** `TodoList.NoticeDueDates(at)` asks each item. An open item due today or tomorrow raises `ItemDueSoon`. One whose due date has passed raises `ItemOverdue`. The item records the due date of each notice it gave (`DueSoonNoticeFor`, `OverdueNoticeFor`). A notice goes out once per due date, and a new due date gets its own.
- **Through the outbox, in one transaction.** The notices map to two integration events, `DueSoonNotice` and `OverdueNotice`, ordered by the item like the others. The notice and the record that it was given are saved together, so a crash can't send a notice twice or lose it.
- **Notifications consumes them** with the handler it already has: a "Due soon:" mail and an "Overdue:" mail to the assignee, through its inbox.
- **Replicas** may run the job at once. The list's version stops the second save, and the job logs the failure and tries again on the next run.

## Consequences

- "Today" is the UTC date, as `DueDate.HasPassed` already reads it. A person in another time zone may get a notice a few hours early or late.
- The job reads at most 50 lists a minute. A backlog bigger than that takes more minutes.
- A list a person changes while the job runs makes the job's save fail on the version, and the next run raises the notices again from the fresh list.
- `DueDateNoticeTests` proves the rule, `DueDateNoticesJobTests` the job against PostgreSQL with a `FakeTimeProvider`, and `NotifyAssigneeTests` the mails.
- After Oskar Dudycz, "To-do list and passage of time patterns combined".
