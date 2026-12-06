---
id: executable-specifications
title: "Executable specifications in plain language"
decisions: [executable-specifications-in-gherkin]
rules: []
steps: [specs, change-checks]
---

# Executable specifications in plain language

## Essence

The behaviour of the app is written as Gherkin scenarios (Given, When, Then) that run against the real server on every build. A scenario that no longer holds fails the build.

## The problem it solves here

The tests say what the code does in C# and TypeScript. A person who wants to know how lists, items and mail behave had to read them. Now `Lists.feature`, `Notifications.feature` and `Session.feature` say it in plain language, and a new rule of the domain is written first as a scenario that someone who does not read C# can review.

## Sketch

```gherkin
Scenario: An event that arrives twice sends one mail
```

The scenarios are in [`tests/Bootstrap.Specs/Features`](../../tests/Bootstrap.Specs/Features/), run by Reqnroll against a real SQL Server and a real Mailpit.

## The cost

The step takes about 30 seconds, most of it starting SQL Server, and the step code is one more thing to maintain. The scenarios count toward neither coverage nor mutation testing.

## The signal that it is missing

Product questions answered by reading tests. Acceptance criteria in an issue that nobody runs.

## When not to apply it

For technical behaviour nobody outside the team reads, such as a retry's backoff, a unit test says it better.

## What enforces it

- `specs` runs the scenarios. A missing or pending step is an error, and an `@ignore`d scenario fails.
- `change-checks` counts each scenario as a test, so a removed or skipped one fails against the base.

## Where it comes from

This repository's own choice, recorded in the decision: Reqnroll, the open-source successor of SpecFlow, which reached its end of life in 2024. The other stacks have Cucumber-JVM, behave, cucumber-js and Godog, which read the same feature files.

## Decision

[Executable specifications: Gherkin scenarios run by Reqnroll against the API](../decisions/2026-12-05-executable-specifications-in-gherkin.md).
