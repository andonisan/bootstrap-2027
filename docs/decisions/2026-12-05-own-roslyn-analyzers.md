---
id: own-roslyn-analyzers
title: "The repository's own Roslyn analyzers: BOOT001 and BOOT002"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-analyzers, api-build]
scope: ["src/Bootstrap.Analyzers/**", ".editorconfig", Directory.Build.props]
modules: []
tags: [analyzers]
---

# The repository's own Roslyn analyzers: BOOT001 and BOOT002

## Context

Meziantou, Roslynator and Sonar cover most C# mistakes. They have no rule for a constructor that takes `IServiceProvider` and resolves its dependencies at run time, which hides them, or for a `catch` that hides the error behind a default value or a log line without the exception.

## Decision

- `src/Bootstrap.Analyzers` (netstandard2.0, Microsoft.CodeAnalysis) holds the rules, and `Directory.Build.props` attaches it to every project as an analyzer. Both rules are errors.
- BOOT001 flags a constructor or primary constructor parameter of type `IServiceProvider`, or of an interface that extends it. The composition root may take one: `.editorconfig` marks `Program.cs` and the `*Module.cs` files with `bootstrap_composition_root = true`, so the exemption is configuration, with no attribute in the code.
- BOOT002 flags a `catch` whose body only returns a default (`null`, `false`, `default`, an empty collection, `Array.Empty`, `Enumerable.Empty`), and a `Log*` call from Microsoft.Extensions.Logging inside a `catch` that does not pass an exception.
- BOOT003 (only the module that declares an integration event may publish it) waited for milestone 2, when modules publish events. It arrived there: `2026-12-05-boot003-integration-event-ownership.md`.
- `tests/Bootstrap.Analyzers.Tests` runs each rule on small sources, with and without the exemption, in the `test-analyzers` step.

## Consequences

- Microsoft.CodeAnalysis is pinned in `Directory.Packages.props`, at or above the version EF Core's design package needs. Central transitive pinning allows one version in the solution.
- The rules match the types they read by their full names. So each test source declares stand-ins under those names: the use case contracts, `Result<T>`, the options API and enough of ASP.NET Core, EF Core and FluentValidation. `Result<T>` is a plain struct there, because the union needs a C# 15 compiler the tests do not load.
- The analyzers use release tracking (`AnalyzerReleases.Shipped.md` and `AnalyzerReleases.Unshipped.md`), which markdownlint and Vale skip.
