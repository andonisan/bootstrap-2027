---
id: one-source-per-rule
title: "Each validation rule is written once"
decisions: [use-cases-behind-decorators]
rules: [CQS009, CQS015]
steps: [api-build, test-analyzers, test-unit]
---

# Each validation rule is written once

## Essence

A rule about a value, such as the length of a title, lives in the value object's factory. The command's validator calls that factory, and so does the domain. The rule and its message are written once.

## The problem it solves here

A title's limit was written twice: in `Title.Create` and in a DataAnnotations attribute on the request. They could drift apart, and the attribute counted the spaces the domain trimmed. Now the validator says `RuleFor(c => c.Title).Creates(Title.Create)`, and the 400 carries the factory's own message.

## Sketch

```csharp
internal sealed class Validator : AbstractValidator<Command>
{
    public Validator() => RuleFor(command => command.Name).Creates(ListName.Create);
}
```

`Creates` is in [`ValidationRules.cs`](../../src/Bootstrap.BuildingBlocks/UseCases/ValidationRules.cs). The request keeps `[MaxText(ListName.MaxLength)]` for the OpenAPI document only.

## The cost

A dependency, FluentValidation, which is Apache-2.0 and brings no other package. A 400 lists the first failure, not each one. A command whose fields cannot be wrong has to say why in `[WithoutValidator("...")]`.

## The signal that it is missing

The same number in an attribute, a validator and an entity. A 400 that accepts a value the domain later refuses with a 422.

## When not to apply it

For a rule that depends on state, such as a full list, the domain decides it when it changes. A validator sees only the command.

## What enforces it

- CQS009, an error in `api-build`: a command without a validator and without `[WithoutValidator]`. Its tests run in `test-analyzers`.
- CQS015, an error in `api-build`: a validator of a command or a query that calls any FluentValidation method other than `RuleFor`, or a `RuleFor` not followed by `Creates`. Its tests are in `UseCaseValidatorTests`, in `test-analyzers`.
- `UseCaseTests` in `test-unit` checks that a validation failure is answered before the handler runs.

## Where it comes from

Oskar Dudycz, ["Explicit validation in C# just got simpler"](https://event-driven.io/en/explicit_validation_in_csharp_just_got_simpler/). Jimmy Bogard, ["Domain command patterns: validation"](https://www.jimmybogard.com/domain-command-patterns-validation/).

## Decision

[One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database](../decisions/2026-12-06-use-cases-behind-decorators.md).
