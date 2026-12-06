---
id: a-circuit-breaker-around-smtp
title: "A circuit breaker around the SMTP send, with Polly"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [test-unit]
scope: [src/Modules/Notifications/Bootstrap.Modules.Notifications/Mail/CircuitBreakingMailSender.cs, src/Modules/Notifications/Bootstrap.Modules.Notifications/Mail/NotificationsOptions.cs, src/Modules/Notifications/Bootstrap.Modules.Notifications/NotificationsModule.cs]
modules: [Notifications]
tags: [resilience]
---

# A circuit breaker around the SMTP send, with Polly

## Context

A send to a frozen SMTP server gives up after `Notifications:SendTimeout`, 10 s ([notifications under chaos](2026-12-05-notifications-under-chaos.md)). The outbox retries each message with its own backoff, but every message still waits the full timeout once per attempt. With fifty mails pending and the server down, the dispatcher spends minutes on timeouts, and the server gets every connection when it comes back.

`SmtpClient` is not an `HttpClient`, so `Microsoft.Extensions.Http.Resilience` doesn't apply to it.

## Decision

- **A decorator, `CircuitBreakingMailSender`,** wraps `SmtpMailSender` with a Polly `ResiliencePipeline` with one strategy, a circuit breaker. It is a singleton: the module has one circuit, shared by every handler.
- **It opens when every send in the last minute failed**, at least `Notifications:BreakAfterFailures` of them (5). A timeout, an `IOException`, a `SocketException` or an `SmtpException` counts. A refused recipient (`SmtpFailedRecipientException`) and a cancellation don't: they say nothing about the server.
- **An open circuit throws Polly's `BrokenCircuitException`** at once, without a connection. The outbox records it as a failed attempt and retries the message with its backoff.
- **After `Notifications:BreakDuration`** (30 s) one send tries the server. If it succeeds the circuit closes, and if it fails the circuit opens again.
- **It runs on the app's `TimeProvider`.** A test moves the break forward with `FakeTimeProvider` instead of waiting.
- **Polly.Core 8.7.0**, the version Aspire 17's hosting packages already bring, pinned in `Directory.Packages.props`. No retry in the pipeline: the outbox already retries.

## Consequences

- With the server down, at most five sends per minute wait the timeout. The rest fail in microseconds and keep their place in the outbox.
- An open circuit still counts as an attempt of each message. A message can reach `Outbox:MaxAttempts` while the circuit is open, as it could before with timeouts; the backoff keeps that to hours, not seconds.
- The circuit is per process. Each instance of the server learns on its own that the SMTP server is down.
- The log says when it opens (a warning) and closes. A metric for the circuit's state is left for when an alert needs it.
- `CircuitBreakingMailSenderTests` proves it with a fake server and `FakeTimeProvider`.
- After Michael Nygard's *Release It!* and Polly's documentation of the circuit breaker strategy.
