---
id: own-analyzers-for-own-conventions
title: "The repository's conventions are analyzers"
decisions: [own-roslyn-analyzers]
rules: [BOOT001, BOOT002]
steps: [api-build, test-analyzers]
---

# The repository's conventions are analyzers

## Essence

A convention of this repository that a compiler can see is a Roslyn analyzer of its own, an error from the first commit, with tests. Its message says what to do instead.

## The problem it solves here

Meziantou, Roslynator and Sonar cover most C# mistakes. They had no rule for a constructor that takes `IServiceProvider` and resolves its dependencies at run time, or for a `catch` that hides the error behind a default value. Those are BOOT001 and BOOT002. The later rules of the domain and the use cases (DDD001, DDD002, CQS002 to CQS011) followed the same path.

## Sketch

```csharp
public static readonly DiagnosticDescriptor NoServiceProviderInjection = new(
    "BOOT001", "Do not inject IServiceProvider", "...", "Design", DiagnosticSeverity.Error, isEnabledByDefault: true,
    helpLinkUri: Practice("own-analyzers-for-own-conventions"), description: "...");
```

The rules are in [`Rules.cs`](../../src/Bootstrap.Analyzers/Rules.cs). `Practice` makes the link to the sheet on GitHub, which an IDE shows next to the diagnostic.

## The cost

An analyzer is code to maintain, with Microsoft.CodeAnalysis pinned to the version the rest of the solution uses. An exemption, such as the composition root, is configuration in `.editorconfig` that someone has to know about.

## The signal that it is missing

The same review comment on every pull request. A rule in a wiki that the code breaks.

## When not to apply it

A convention a compiler cannot see, such as a naming habit in prose, or one an existing analyzer already covers. Turn that analyzer on instead of writing a new one.

## What enforces it

- BOOT001 (no `IServiceProvider` in a constructor outside the composition root) and BOOT002 (no swallowed exception) are errors in `api-build`.
- `test-analyzers` runs each rule on small sources, with and without its exemption.

## Where it comes from

Gérald Barré, ["The Roslyn analyzers I use"](https://www.meziantou.net/the-roslyn-analyzers-i-use.htm) and ["How to test a Roslyn analyzer"](https://www.meziantou.net/how-to-test-a-roslyn-analyzer.htm).

## Decision

[The repository's own Roslyn analyzers: BOOT001 and BOOT002](../decisions/2026-12-05-own-roslyn-analyzers.md).
