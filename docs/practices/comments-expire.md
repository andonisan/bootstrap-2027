---
id: comments-expire
title: "No comments in the code, except one that expires"
decisions: [comments-expire]
rules: [BOOT004, BOOT005]
steps: [api-build, test-analyzers, comments, loop-test]
---

# No comments in the code, except one that expires

## Essence

Names and tests say what the code does. Decisions, practice sheets and commits say why. A comment is allowed only when it is temporary, and then it starts with the day it expires, at most 90 days ahead: `// until 2027-02-15: reason`. The day after, the build fails.

## The problem it solves here

The repository had about 1,500 comment lines. Most repeated the line under them. Others gave a reason that a decision already gave, and two copies of a reason drift apart. A budget on each diff kept them few, but every change could still add some, and nothing ever checked one again. When the comments went, their reasons moved: the cookies the chaos tests send themselves went to `docs/chaos.md`, the `SameSite=Lax` of the sign-in cookies to the sign-in decision, a script's header to its `--help`. A comment that waits for something, such as an upstream fix, now says until when, as a release flag does with its remove-by day.

## Sketch

```csharp
// until 2027-02-15: the SDK drops the header on retries; remove with the 11.0.3 bump
request.Headers.Add("Idempotency-Key", key);
```

The rule is [`CommentsExpireAnalyzer.cs`](../../src/Bootstrap.Analyzers/CommentsExpireAnalyzer.cs) for C# and [`check-comments.mjs`](../../scripts/check-comments.mjs) for TypeScript, JavaScript and CSS. Both take today from `BOOTSTRAP_TODAY`, else the UTC date, which [`Directory.Build.props`](../../Directory.Build.props) passes to the analyzer as `BootstrapToday`.

## The cost

A reason takes longer to write in a decision than above a line, and a reader has to look for it there. `node scripts/check-decisions.mjs --for <path>` and `git log -L` find it. Suppressing a warning takes a `[SuppressMessage]` with its `Justification`, or a line in `.editorconfig` and a sentence in a decision. Each temporary comment costs a commit on its day.

## The signal that it is missing

A comment that says what the next line does. A `// TODO` from two years ago. A `<summary>` that repeats the method's name. A comment that contradicts the code under it. A `#pragma warning disable` whose reason is gone.

## When not to apply it

In a library whose public API is read through IntelliSense and a generated reference, the XML docs are the product: keep `<summary>` there and turn on CS1591. In a repository that people read more than they change, such as a tutorial, the comments are the text. Configuration and markup (YAML, TOML, HTML, MSBuild) keep their comments here.

## What enforces it

- BOOT004 fails `api-build` on a C# comment without a valid day, and BOOT005 on a `#pragma warning disable`. `test-analyzers` runs their tests in `tests/Bootstrap.Analyzers.Tests/CommentsExpireTests.cs`.
- `comments` runs `scripts/check-comments.mjs` over every TypeScript, JavaScript and CSS file and the analyzers' own C#, and fails on a `[SuppressMessage]` without a `Justification`.
- `loop-test` runs the script's tests in `scripts/comments/`.

## Where it comes from

Robert C. Martin, *Clean Code*, chapter 4: a comment makes up for code that fails to express itself. Kent Beck and Martin Fowler, ["Code Smells"](https://martinfowler.com/bliki/CodeSmell.html) in *Refactoring*: a comment is often deodorant over a smell. The expiry day is this repository's own, taken from its release flags and their remove-by day.

## Decision

[No comments in the code, except one that expires](../decisions/2026-12-06-comments-expire.md).
