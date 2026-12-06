---
id: anti-slop-checks
title: "Checks for the patterns of hurried code and prose"
decisions: [anti-slop-layer]
rules: [S2699, S2187, S2486, S1135, S125, S4144, S3241]
steps: [slopwatch, aislop, prose, slopcheck, ai-guard, sonar-rules]
---

# Checks for the patterns of hurried code and prose

## Essence

Code and prose written in a hurry, by a person or by an agent, share patterns that a tool can find. Each tool is a step of its own, pinned, and runs on every change.

## The problem it solves here

A catch that swallows the error, an `async` with nothing to wait for, a test without an assertion, a package name nobody published, a doc padded with filler. On adoption, Vale found 75 findings in the docs, and ai-guard found `async` functions with no `await` in four test fakes. These sheets pass Vale too.

## Sketch

```text
slopwatch (C#)  aislop (repository)  Vale + ai-tells (Markdown)  slopcheck (package names)  ai-guard (web)
```

The steps are in [`verify.mjs`](../../scripts/verify.mjs), with their settings in [`.vale.ini`](../../.vale.ini) and [`.aislop/config.yml`](../../.aislop/config.yml).

## The cost

Vale at error level rewrites a lot of prose, and some of its rules are off, each with its reason in `.vale.ini`. Tools through `npx` run outside the lockfile. ai-guard needs a parser of its own, because the web compiles with TypeScript 7.

## The signal that it is missing

Tests that assert nothing. Commented-out code and TODOs that stay. Docs that say the same thing three times.

## When not to apply it

For a generated file or a fixed format, such as the analyzers' release files, the rules are off.

## What enforces it

- `slopwatch`, `aislop`, `prose`, `slopcheck` and `ai-guard`, one step per tool.
- Sonar's S2699 (a test without an assertion), S2187 (a test class without tests), S2486 (an ignored exception), S1135 (a TODO), S125 (commented-out code), S4144 (two identical methods) and S3241 (an unused return value), kept current by `sonar-rules`.

## Where it comes from

Lauren Tan, ["All Code Is Slop (Except Mine)"](https://www.youtube.com/watch?v=O_zcc6Xl12g). Geoffrey Huntley, ["slop"](https://ghuntley.com/slop/).

## Decision

[Anti-slop checks: one step per tool, pinned, CLI or container or npx](../decisions/2026-12-05-anti-slop-layer.md).
