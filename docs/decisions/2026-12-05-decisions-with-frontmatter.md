---
id: decisions-with-frontmatter
title: "Decisions have frontmatter, and a script checks it and lists the decisions for a path"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [decisions]
scope: ["docs/decisions/*.md", scripts/check-decisions.mjs, "scripts/decisions/**"]
modules: []
tags: [docs, agents]
---

# Decisions have frontmatter, and a script checks it and lists the decisions for a path

## Context

The decisions in `docs/decisions/` had their status and date as two bullets under the title, and no field an agent could filter on. To learn which decisions apply to a file, an agent had to read all of them. And a decision said in prose which step enforced it, or didn't say, and nothing checked that the step existed.

## Decision

- **Each decision starts with YAML frontmatter.** `id` (the file name without its date), `title` (the H1), `status` (`proposed`, `accepted`, `superseded` or `deprecated`), `date`, `supersedes` and `superseded-by`, `enforced-by` (the ids of the `aspire do ci` steps that fail when the decision is broken), `scope` (globs of the paths it governs), `modules` (`Todos`, `Notifications`, or empty for the whole repository) and `tags`. When no step enforces a decision, its `enforced-by` is empty and its `unenforced-reason` says why. The H1 and the body stay as they were.
- **A strict subset of YAML.** One `key: value` per line, where a value is `null`, a scalar or a one-line list. A scalar that isn't a plain word or path is double-quoted. The block is valid YAML, and the script reads it without a parser package.
- **The `decisions` step runs `scripts/check-decisions.mjs`.** It fails on a missing, unknown or invalid field. It also fails on an id that differs from the file name or appears twice, a title that differs from the H1, and a date that differs from the file's. It checks each step in `enforced-by` against `node scripts/verify.mjs --list` and each `scope` glob against the files git tracks. A module has to be a folder of `src/Modules/`. Each `supersedes` entry needs the matching `superseded-by`, and the reverse. The step refuses a superseded decision without a successor, an accepted one with neither `enforced-by` nor `unenforced-reason`, and a leftover Status or Date bullet. Its `node --test` tests (`scripts/decisions/check-decisions.test.mjs`, run by `loop-test`) build a git repository per fixture in `scripts/decisions/fixtures/`.
- **The lookup for agents.** `node scripts/check-decisions.mjs --for <path>` prints the id, status, title and file of each decision whose scope matches a file, or a file inside a folder. The contract of the `propose` stage names it (`node scripts/loop/done.mjs propose --help`).
- **The linters read the frontmatter.** markdownlint takes the block as frontmatter. `.markdownlint-cli2.jsonc` stops MD025 and MD041 from counting its `title` as a heading. Each decision still needs its H1.

## Consequences

- The `enforced-by` lists were filled from what each decision says. The start from scratch, the Vite SPA and the SKIP rule had an empty `enforced-by`, and their `unenforced-reason` said why. The first is history. The second was a choice of framework, and the web steps would pass after a move off Vite. It now lists `web-lint` and `web-test`. The third is code in `scripts/verify.mjs`, and no step runs it with `CI` set.
- A scope glob that stops matching, after a file is moved or deleted, fails the step. The scopes have to follow the code.
