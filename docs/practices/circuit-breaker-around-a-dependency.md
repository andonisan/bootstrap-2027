---
id: circuit-breaker-around-a-dependency
title: "A circuit breaker stops calling a dependency that is down"
decisions: [a-circuit-breaker-around-smtp]
rules: []
steps: [test-unit]
---

# A circuit breaker stops calling a dependency that is down

## Essence

After a run of failures the caller stops calling the dependency for a while and fails at once. Then it lets one call through to find out whether the dependency is back.

## The problem it solves here

Mailpit freezes with fifty mails pending. Without a breaker each mail waits the 10 s send timeout on every attempt, and the dispatcher spends its time on timeouts. With one, five sends time out, the circuit opens, and the other mails fail at once and wait their turn in the outbox.

## Sketch

```csharp
new ResiliencePipelineBuilder { TimeProvider = clock }
    .AddCircuitBreaker(new CircuitBreakerStrategyOptions
    {
        FailureRatio = 1.0,
        MinimumThroughput = settings.BreakAfterFailures,
        BreakDuration = settings.BreakDuration,
        ShouldHandle = new PredicateBuilder().Handle<TimeoutException>() /* … */,
    })
    .Build();
```

The decorator is [`CircuitBreakingMailSender.cs`](../../src/Modules/Notifications/Bootstrap.Modules.Notifications/Mail/CircuitBreakingMailSender.cs).

## The cost

A package, two settings and a state per process that the code doesn't show. Picking which errors count takes care: a bad address must not stop the mail of everyone else.

## The signal that it is missing

A queue that drains slowly while a dependency is down, made of timeouts, and a burst of connections when it comes back.

## When not to apply it

When each call already fails fast, or when nothing else waits on the calls: the breaker then only hides the errors.

## What enforces it

`test-unit` runs `CircuitBreakingMailSenderTests`: three timeouts open it, the break ends on a `FakeTimeProvider`, a refused recipient and one success among failures keep it closed.

## Where it comes from

Michael Nygard, *Release It!*, the circuit breaker pattern. Polly's documentation of the circuit breaker strategy.

## Decision

[A circuit breaker around the SMTP send, with Polly](../decisions/2026-12-06-a-circuit-breaker-around-smtp.md).
