---
id: tests-on-microsoft-testing-platform
title: "Tests run on Microsoft.Testing.Platform, with coverlet.MTP"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-unit, test-functional, api-coverage]
scope: [global.json, tests/Directory.Build.props, "tests/**/*.csproj"]
modules: []
tags: [tests]
---

# Tests run on Microsoft.Testing.Platform, with coverlet.MTP

## Context

xUnit v3 4.x runs on Microsoft.Testing.Platform (MTP). On the .NET 10 SDK and later, MTP no longer runs under `dotnet test`'s VSTest mode, so the VSTest collector `coverlet.collector` cannot measure coverage.

## Decision

`global.json` opts `dotnet test` into MTP (`"test": { "runner": "Microsoft.Testing.Platform" }`), test projects set `UseMicrosoftTestingPlatformRunner`, and coverage comes from `coverlet.MTP` (`--coverlet --coverlet-output-format cobertura`). `scripts/verify.mjs` merges the reports with ReportGenerator, a local dotnet tool, and checks the floors per assembly.

## Consequences

- `dotnet test --project <path>` is the command. `Microsoft.NET.Test.Sdk` and `xunit.runner.visualstudio` are not referenced.
- IDEs that only speak VSTest need their MTP support turned on.
