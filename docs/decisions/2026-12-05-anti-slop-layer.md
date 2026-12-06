---
id: anti-slop-layer
title: "Anti-slop checks: one step per tool, pinned, CLI or container or npx"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [slopwatch, aislop, prose, slopcheck, ai-guard, sonar-rules]
scope: [scripts/verify.mjs, ".slopwatch/baseline.json", ".aislop/config.yml", ".vale.ini", scripts/sonar-rules.mjs, "**/*.md"]
modules: []
tags: [anti-slop, quality]
---

# Anti-slop checks: one step per tool, pinned, CLI or container or npx

## Context

Code and prose written in a hurry, by a person or by an agent, share some patterns: a catch that swallows the error, an `async` with nothing to wait for, a test without an assertion, a package name nobody published, a doc padded with filler. The analyzers and the gates catch part of it. These tools catch more, and each one is cheap enough to run on every change.

## Decision

Each tool is its own step in `scripts/verify.mjs`, at a pinned version. The step runs the CLI when it is on the path, else a pinned container or `npx`, else prints SKIP with the reason.

| Step | Tool | Over | What it found on adoption |
| --- | --- | --- | --- |
| `slopwatch` | dotnet-slopwatch 0.5.0, a local tool, `--fail-on warning` | C# and MSBuild files | Nothing. The baseline in `.slopwatch/baseline.json` is empty, and the step fails if it ever has an entry. |
| `aislop` | aislop 0.24.0 through `npx`, only its `ai-slop` engine (`.aislop/config.yml`), telemetry off | The whole repository | Nothing: 100 out of 100. |
| `prose` | Vale 3.29.0 (`mise`, else `jdkato/vale`) with vale-ai-tells 1.37.0 at `MinAlertLevel = error` | Tracked Markdown | 75 findings. 47 were fixed in the text: semicolons split into sentences, figures of speech replaced by the literal claim, two explainer headings renamed. 25 came from ColonUsage, VerbTricolon and NounString, which `.vale.ini` turns off with the reason for each. 3 were in the owner's brief, which Vale skipped until its rewrite. Vale lints it now. |
| `slopcheck` | slopcheck 0.2.0 through `npx` | Tracked Markdown, YAML and JSON | Nothing: no doc tells anyone to install a package that does not exist. |
| `ai-guard` | eslint-plugin-ai-guard 1.4.7, its CLI only, `--fail-on high` | `apps/web` | `async` functions with no `await`, in four test fakes. They now return `Promise.resolve`. |

Sonar adds S2699 (a test without an assertion), S2187 (a test class without tests), S2486 (an ignored exception), S1135 (a TODO), S125 (commented-out code), S4144 (two identical methods) and S3241 (an unused return value) through `scripts/sonar-rules.mjs`.

## Consequences

- aislop 0.24.0 was four days old when it was pinned, under the week that `minimumReleaseAge` asks of every package. It runs through `npx`, outside the lockfile, and was named for this repository. The next bump goes to a release that is at least a week old.
- ai-guard runs through `npx` with its own parser: `@typescript-eslint/parser` 8.74.0 and TypeScript 6.0.3. The web compiles with TypeScript 7, which has no JavaScript API for a parser to load. The web keeps Biome as its only linter and doesn't get an ESLint config.
- slopwatch gets the tracked files as a list. Walking the tree on its own, it follows StrykerJS's sandbox links forever.
- ai-guard runs on a copy of the tracked files, not on `apps/web` itself, where Vitest and Stryker create and delete folders while it scans.
- `docs/decisions/2026-12-05-start-from-scratch.md`, the owner's brief, was kept out of Vale at first. Its rewrite passes Vale, and the exclusion is gone.
- When `minimumReleaseAge` refused a dependency, the version went down to the newest release at least a week old: Biome 2.6.9, `@testing-library/user-event` 14.6.13, `@vitejs/plugin-react` 6.3.0 and Vite 8.4.0.
