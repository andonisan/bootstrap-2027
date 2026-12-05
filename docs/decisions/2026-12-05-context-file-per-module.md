---
id: context-file-per-module
title: "Each module has a CONTEXT.md generated from the model"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: domain-glossaries
enforced-by: [model, loop-test, markdown, prose]
scope: [scripts/model.mjs, ".agents/skills/refine/SKILL.md", ".agents/skills/propose/SKILL.md"]
modules: [Todos, Notifications]
tags: [architecture, docs, agents]
---

# Each module has a CONTEXT.md generated from the model

Superseded by [a glossary per context, and a map of them](2026-12-05-domain-glossaries.md). The `CONTEXT.md` files and `scripts/model/context.mjs` are gone, and git keeps them. The scope lists only the files that remain.

## Context

`refine` and `propose` have to say which module a change belongs to and which other modules it reaches. Until now they deduced it from the code and from `ARCHITECTURE.md`, on every issue. The model already has the answer (see [one model from the code](2026-12-05-one-model-from-the-code.md)), but `docs/model/model.json` describes the whole repository, and a reader who works in one module needs a small part of it.

## Decision

- **One `src/Modules/<Name>/CONTEXT.md` per module, written by `scripts/model.mjs`.** `scripts/model/context.mjs` holds the pure functions: `moduleContext` gives the frontmatter and `contextMarkdown` the file. Nobody edits the file by hand.
- **Frontmatter for tools, in the subset the decisions use.** One `key: value` per line and one-line lists, so `parseFrontmatter` of `scripts/check-decisions.mjs` reads it and the repository doesn't need a YAML package. The keys, in this order: `module`, `summary` (when the module class has an XML summary), `paths`, `tests`, `schema`, `tables`, `publishes`, `subscribes` (event, then handler), `domain-events`, `endpoints` (method, route, then the `operationId` of `docs/contracts/openapi.json`), `depends-on` and `used-by` (module, then the pattern of the context map), `decisions` and `generated-by`. Lists are sorted. It has neither dates nor line numbers. The file changes only when the module does.
- **A short body for readers,** written from the same facts: what the module does, what it publishes and who handles it, what it listens to, its neighbours, its decisions as links, and where its code and tests are.
- **`paths` and `tests` come from the tracked files.** The Contracts project is the one the model names. A test folder counts when it is a test project named after the module's project, or a folder with the module's name inside another test project.
- **The `model` step is the gate.** `node scripts/model.mjs --check` fails when a committed `CONTEXT.md` differs from what the code gives, and on a `CONTEXT.md` in a module folder the model does not know. `loop-test` runs the tests of the rendering against the fixture model. `markdown` and `prose` lint the generated files like any other document.
- **The skills read it first.** `refine` and `propose` open the `CONTEXT.md` of each module the issue names before the code. The module a change belongs to and the modules it touches come from `used-by`, `depends-on` and `subscribes`.

A Markdown file with frontmatter next to the code is a common convention. Any agent and any editor reads it without a plugin, and it is loaded only by someone who works in that folder.

## Left out, and the signal that brings each back

- **A queryable index of the model.** Not while `docs/model/model.json` fits in one read: it is about 22 KB today. The signal is the file passing 200 KB, or the health signal `ci.step.model` passing 300 seconds on the CI runner (between 70 and 120 in the last builds).
- **A code graph.** Not while the module level answers where a change belongs. The signal is `refine` or `propose` ending in `gaps` or `blocked` because `CONTEXT.md` could not tell two places inside one module apart.
- **An MCP server.** Not while the readers are files and `scripts/ask.mjs`. The signal is a second tool that needs the same query the first one already makes.

## Consequences

- A change to a module's endpoints, events, handlers, tables, relationships, test folders or decisions changes its `CONTEXT.md`, and `node scripts/model.mjs` has to run before the commit.
- A new test folder shows in `tests` once git tracks it.
- `specs` is not a key: no tag or mapping joins a `.feature` file to a module, and the file names alone are not evidence.
- `summary` is absent today, because neither module class has an XML summary.
