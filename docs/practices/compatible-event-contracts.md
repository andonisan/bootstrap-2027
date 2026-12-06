---
id: compatible-event-contracts
title: "An event's shape changes compatibly, or the event gets a new version"
decisions: [event-contracts-change-compatibly]
rules: []
steps: [model, loop-test]
---

# An event's shape changes compatibly, or the event gets a new version

## Essence

An integration event is a contract with the modules that read it. A change that a reader of the old payload can't follow is published as a new event, `<Name>V2`, never as an edit.

## The problem it solves here

Notifications reads `Assignment` rows that the outbox wrote before a deploy. If `title` became `name`, those rows would arrive without the field the handler reads, and the mail would fail until someone noticed. The model step now compares `docs/contracts/asyncapi.json` with the base commit and fails on that rename, where before a regenerated file passed.

## Sketch

```text
compatible: Reminder: new message
compatible: Assignment.priority: new optional field
BREAKING: Assignment.title: field removed or renamed (publish it as AssignmentV2 instead)
```

The rules are in [`compat.mjs`](../../scripts/model/compat.mjs), called from [`model.mjs`](../../scripts/model.mjs).

## The cost

A breaking change takes two events for a while and a handler for each. A field can't be renamed in place, even when every consumer is in the same repository.

## The signal that it is missing

A contract file that is regenerated and committed with every change, and consumers that fail after a deploy on messages written before it.

## When not to apply it

When there is no stored message and no consumer outside the change, as with an event still behind a release flag that nothing handles yet, a version is ceremony.

## What enforces it

- `model` compares the integration events with the base commit and fails on a breaking change.
- `loop-test` runs `scripts/model/compat.test.mjs`, a test per rule.

## Where it comes from

Derek Comartin, ["Event-driven architecture coupling"](https://codeopinion.com/event-driven-architecture-coupling/). Ian Robinson, ["Consumer-driven contracts: a service evolution pattern"](https://martinfowler.com/articles/consumerDrivenContracts.html).

## Decision

[An integration event changes only in ways its consumers can read, or gets a new versioned name](../decisions/2026-12-06-event-contracts-change-compatibly.md).
