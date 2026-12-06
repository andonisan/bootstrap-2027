---
id: time-from-a-provider
title: "The time comes from a TimeProvider"
decisions: [results-and-a-domain-without-primitives]
rules: [RS0030]
steps: [api-build, test-unit]
---

# The time comes from a TimeProvider

## Essence

The code takes the time, timers and delays from an injected `TimeProvider`, and the tests control it with `FakeTimeProvider`.

## The problem it solves here

An item is overdue once the day after its due date has begun in UTC. With `DateTimeOffset.UtcNow` in the domain, a test of that rule waits for midnight or guesses. With a `TimeProvider`, the unit tests check one tick before that instant, the instant and one tick after. The outbox's retries double their wait, and with a fake clock a test advances time instead of sleeping.

## Sketch

```text
P:System.DateTimeOffset.UtcNow;Take the time from an injected TimeProvider: GetUtcNow() (why: docs/practices/time-from-a-provider.md)
M:System.Threading.Tasks.Task.Delay(System.TimeSpan);Use Task.Delay(TimeSpan, TimeProvider, CancellationToken) (why: ...)
```

The list is [`BannedSymbols.txt`](../../BannedSymbols.txt). A handler takes `TimeProvider clock` in its constructor, as `CreateList` does.

## The cost

One more constructor parameter in each class that needs the time. A library that reads the clock on its own escapes the rule.

## The signal that it is missing

Tests with `Thread.Sleep` or `Task.Delay` in them. Tests that fail around midnight, at the end of a month or in another time zone. A `DateTime.Now` next to a `DateTime.UtcNow` in the same codebase.

## When not to apply it

A throwaway script or a tool that never needs a test of its timing.

## What enforces it

- RS0030 (Microsoft.CodeAnalysis.BannedApiAnalyzers), an error in `code-patterns.globalconfig`, fails `api-build` on any API in `BannedSymbols.txt`. Each line says what to use instead.
- The time rules of the domain and the outbox are unit tested with `FakeTimeProvider` in `test-unit`.

## Where it comes from

Andrew Lock, ["Avoiding flaky tests with TimeProvider and ITimer"](https://andrewlock.net/exploring-the-dotnet-8-preview-avoiding-flaky-tests-with-timeprovider-and-itimer/). Milan Jovanović, ["Test time-dependent code without waiting"](https://www.milanjovanovic.tech/blog/test-time-dependent-code-without-waiting).

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md).
