---
id: executable-specifications-in-gherkin
title: "Executable specifications: Gherkin scenarios run by Reqnroll against the API"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [specs, change-checks]
scope: ["tests/Bootstrap.Specs/**", scripts/change/inventory.mjs]
modules: [Todos, Notifications]
tags: [tests]
---

# Executable specifications: Gherkin scenarios run by Reqnroll against the API

## Context

The tests say what the code does in C# and TypeScript. A person who wants to know how lists, items and mail behave has to read them, or the code. The behaviour can also be written as scenarios in plain language (Given, When, Then) that run on every build. A scenario that no longer holds fails `aspire do ci`.

There were two places to run them. Reqnroll on .NET, against the API through the infrastructure the functional tests already have, or playwright-bdd on the web's end-to-end tests. SpecFlow, the .NET tool most examples still name, reached its end of life in 2024. Reqnroll is its open-source successor.

## Decision

- Reqnroll 3.3.4 (`Reqnroll.xunit.v3`), on xunit.v3 and Microsoft Testing Platform like every other test project. The scenarios are in `tests/Bootstrap.Specs/Features/`: `Lists.feature` (add, assign, complete, due dates and overdue, the validation limits as Scenario Outlines, a full list) and `Notifications.feature` (assigning or completing an item mails the assignee, nobody gets mail for an unassigned item, and an event that arrives twice sends one mail).
- They run against the whole server (`WebApplicationFactory`), a real SQL Server with each module on its own login and a real Mailpit, the way `Bootstrap.Modules.Notifications.FunctionalTests` runs. The project links that project's Mailpit reader, delivery probe and module logins instead of copying them. The step code calls the app over HTTP and uses only its public contracts. "Arrives twice" publishes the stored outbox message again, as the outbox would after a crash.
- Each scenario names people (Ana, Bea, Carla); the steps turn each name into an assignee unique to the scenario, so scenarios run in parallel without reading each other's mail.
- A step of its own, `specs`, which starts one SQL Server and one Mailpit container for it. Inside `test-functional` it would share that step's containers, but its result would hide among the functional tests and the coverage those feed. It adds one SQL Server container while `aspire do ci` runs. The step writes a JUnit report and Reqnroll's HTML and Cucumber messages reports to `.verify/specs/`, which CI keeps as an artifact.
- A skipped or unfinished scenario fails. `reqnroll.json` turns a missing or pending step into an error, `--fail-skips on` turns an `@ignore`d scenario into a failure, and `scripts/change/inventory.mjs` reads `.feature` files: a scenario is a test (an outline is one per Examples row) for `change-checks` and the health board's `tests.count`, and an added `@ignore` tag is a skip.
- In other stacks the tools are Cucumber-JVM (Java, Kotlin), behave or pytest-bdd (Python), cucumber-js or playwright-bdd (JavaScript, TypeScript) and Godog (Go). They read the same feature files, with the step code written in each language.

## Consequences

- The scenarios are slower than unit tests: the step takes about 30 seconds, most of it starting SQL Server.
- Mutation testing does not run the scenarios. Stryker.NET mutates with `tests/Bootstrap.UnitTests` only. Adding a project that needs two containers would multiply the time of `mutation-api`. The rules the scenarios state are also unit tested.
- The scenarios don't count toward the API's coverage floors: `specs` doesn't write a Cobertura report, so `api-coverage` reads the same tests as before.
- A new rule of the domain is written first as a scenario in plain language, which a person who does not read C# can review.
