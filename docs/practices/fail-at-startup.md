---
id: fail-at-startup
title: "A wrong setting stops the app at startup"
decisions: [results-and-a-domain-without-primitives, use-cases-behind-decorators]
rules: [OPT001]
steps: [api-build, test-analyzers, test-unit]
---

# A wrong setting stops the app at startup

## Essence

The app checks what it can before it takes a request: its options, its container and its catalogs. A missing or wrong value stops it at startup, with a message.

## The problem it solves here

An options type bound from configuration is read the first time the container resolves it. A wrong `Outbox:MaxAttempts` would show up minutes later, in the dispatcher, as an odd failure. Now each `AddOptions<T>()` chain ends with `ValidateOnStart`, the options have a validator with their ranges, and the container validates its registrations and scopes on build in every environment. The flag and permission catalogs refuse a malformed or duplicate entry when the app starts.

## Sketch

```csharp
services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.Section)
    .ValidateWith(new OutboxOptionsValidator()).ValidateOnStart();
```

The options and their validators are in [`OutboxOptions.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/OutboxOptions.cs) and [`MessagingExtensions.cs`](../../src/Bootstrap.BuildingBlocks/Messaging/MessagingExtensions.cs). The container's settings are in [`Program.cs`](../../src/Bootstrap.Server/Program.cs).

## The cost

Startup takes a little longer. A test that builds a host has to give it valid settings.

## The signal that it is missing

An error about configuration that appears long after a deploy, on the first request that needs the value. A service that cannot be resolved, found by a user.

## When not to apply it

For a setting that is optional and has a safe default, the check is the default itself. A setting that can change while the app runs needs a check where it is read too.

## What enforces it

- OPT001, an error in `api-build`: an `AddOptions<T>()` chain without `ValidateOnStart`. Its tests run in `test-analyzers` (`OptionsValidatedOnStartTests`).
- `OptionsOnStartTests` and the catalog tests in `test-unit` start the app with wrong values and expect it to stop.

## Where it comes from

Milan Jovanović, ["Options pattern validation in ASP.NET Core with FluentValidation"](https://www.milanjovanovic.tech/blog/options-pattern-validation-in-aspnetcore-with-fluentvalidation). Michael Nygard, [*Release It!*](https://pragprog.com/titles/mnee2/release-it-second-edition/), on failing fast.

## Decision

[Result for expected failures, a domain without primitives, one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md), and the options validators in [use cases behind decorators](../decisions/2026-12-06-use-cases-behind-decorators.md).
