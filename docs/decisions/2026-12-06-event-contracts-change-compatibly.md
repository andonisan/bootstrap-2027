---
id: event-contracts-change-compatibly
title: "An integration event changes only in ways its consumers can read, or gets a new versioned name"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [model, loop-test]
scope: [scripts/model.mjs, scripts/model/compat.mjs, scripts/model/compat.test.mjs, docs/contracts/asyncapi.json]
modules: [Todos, Notifications]
tags: [messaging, modules]
---

# An integration event changes only in ways its consumers can read, or gets a new versioned name

## Context

`node scripts/model.mjs --check` fails when `docs/contracts/asyncapi.json` differs from what the code gives, and regenerating the file makes it pass, whatever the change was. A field removed from `Assignment` passes the same way as a new message. The outbox keeps rows written before a deploy, and Notifications reads them after it. A consumer reads both versions of an event's payload.

## Decision

- **The model step compares the events with the base commit.** `scripts/model/compat.mjs` reads the AsyncAPI document of the base (`BASE_REF`, else the merge base with `origin/main`, else `HEAD`) and the one the code gives, message by message and field by field.
- **Compatible, and printed:** a new message, and a new field that may be missing or null.
- **Breaking, and the step fails:** a message removed, a field removed or renamed, a field's type or format changed, a new field that is required and not nullable, and a field that turns required or turns optional.
- **A breaking change gets a new name.** The new payload goes out as `<Name>V2` next to the old message. Once nothing publishes or reads the old one, it can go, since a later version replaces it.
- On a push to `main`, the base is the pushed commit itself. The check fails a pull request, and a laptop's commits before the push.

## Consequences

- Renaming a property of a contract record fails the step until the event is versioned.
- The rules read the AsyncAPI schemas, so they hold for any module that publishes events, in any language that writes the same document.
- `scripts/model/compat.test.mjs`, run by `loop-test`, covers each rule.
- After Derek Comartin ("Event-driven architecture coupling") and Ian Robinson ("Consumer-driven contracts"), on the coupling an event's shape creates.
