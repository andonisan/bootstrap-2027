---
id: if-match-against-lost-updates
title: "If-Match against lost updates, and a 409 that says what changed"
decisions: [flags-managed-from-a-screen]
rules: []
steps: [test-unit, test-functional, web-test]
---

# If-Match against lost updates, and a 409 that says what changed

## Essence

A client that changes a resource sends back the version it read in `If-Match`. When someone changed it in between, the answer is a 409 with the resource as it is now in its body.

## The problem it solves here

Ana and Bea open the flags screen. Ana turns `live-refresh` on. Bea, still looking at "off", saves and turns it off again without knowing. Without a check, Bea's write replaces Ana's and nobody sees it. The row's version (PostgreSQL's `xmin`) already detects the race in the database (see [optimistic concurrency per aggregate](optimistic-concurrency-per-aggregate.md)). `If-Match` takes that version across HTTP, and `current` in the 409 lets the screen show the new state without another request.

## Sketch

```http
PUT /api/admin/flags/live-refresh
If-Match: "AAAAAAAAB9E="

409 { "type": "urn:bootstrap:conflict:flag.changed", "current": { "state": "On", "version": "AAAAAAAAB9I=", ... } }
```

The version is read in [`FlagView.cs`](../../src/Modules/Flags/Bootstrap.Modules.Flags/Features/Flags/FlagView.cs) and checked in [`FlagSettings.cs`](../../src/Modules/Flags/Bootstrap.Modules.Flags/Features/Flags/FlagSettings.cs). The web sends it from [`flagsApi.ts`](../../apps/web/src/pages/flags/api/flagsApi.ts).

## The cost

A change needs a read first, and the client has to keep the version with the form. The API refuses a missing `If-Match`, and a quick script has to read before it writes. The conflict body is a second view of the resource, to change whenever the first one changes.

## The signal that it is missing

"I set it and someone set it back", with no trace of a second write. PUT requests that take only the new state, and 409 answers that say "try again" and leave the client to guess what changed.

## When not to apply it

For a resource only one person edits, or one where the last write is the right answer (a user's own preferences), the extra read buys nothing.

## What enforces it

- `test-unit` checks that `If-Match` must be a quoted, strong tag in base64, and that a conflict puts `current` into the problem.
- `test-functional` checks that a stale `If-Match` is a 409 with the flag as it is now, and that a missing one is a 400 on `IfMatch`.
- `web-test` checks that the screen sends the version, opens the conflict dialog on a 409 and shows the new state.

## Where it comes from

RFC 9110, [section 13.1.1, If-Match](https://www.rfc-editor.org/rfc/rfc9110#section-13.1.1), on conditional requests that prevent the lost update problem. Returning the current state in the conflict body is this repository's own choice.

## Decision

[Feature flags: kinds, ops and permission state in the database, managed from a screen](../decisions/2026-12-06-flags-managed-from-a-screen.md).
