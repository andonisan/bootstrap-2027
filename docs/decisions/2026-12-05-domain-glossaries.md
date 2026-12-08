---
id: domain-glossaries
title: "Each module has a glossary written by hand, and GLOSSARY-MAP.md is generated from them and the model"
status: accepted
date: 2026-12-05
supersedes: [context-file-per-module]
superseded-by: null
enforced-by: [model, loop-test, markdown, prose]
scope: ["src/Modules/*/GLOSSARY.md", GLOSSARY-MAP.md, scripts/model/glossary.mjs, scripts/model.mjs, ".markdownlint-rules.cjs", ".agents/skills/refine/SKILL.md", ".agents/skills/propose/SKILL.md"]
modules: [Todos, Notifications]
tags: [architecture, docs, agents]
---

# Each module has a glossary written by hand, and GLOSSARY-MAP.md is generated from them and the model

## Context

`refine` and `propose` have to say which module a change belongs to, which other modules it reaches, and they have to name things the way the domain does. The [context file per module](2026-12-05-context-file-per-module.md) gave them a generated `CONTEXT.md` per module: endpoints, tables, handlers, neighbours and decisions. Those are facts of the code, and `docs/model/model.json` and `docs/contracts/` already hold them. What no file held was the language: what a **List**, an **Item** or an **Assignment** is, and which words the code uses for the same thing.

The `domain-modeling` skill of [mattpocock/skills](https://github.com/mattpocock/skills) (MIT, read at commit [`f72828b`](https://github.com/mattpocock/skills/tree/f72828b1963140a33111a18bb3c4c64ebac305bc/skills/engineering/domain-modeling)) has a convention for exactly that, and agents that have his skills installed already read it.

## Decision

- **His convention, as written.** A repository with more than one context has a `GLOSSARY-MAP.md` at the root, with a `## Contexts` list that links each context's `GLOSSARY.md` and a `## Relationships` list. Each module is a context, and its `src/Modules/<Name>/GLOSSARY.md` follows his `GLOSSARY-FORMAT.md`: the context's name as H1, one or two sentences on what it is, then `## Language` with each term in bold, a definition of what the thing is, and an `_Avoid_:` line with the synonyms not to use. A glossary contains only terms of this domain, and nothing about how the code works: no tables, outbox, handlers or endpoints.
- **The glossaries are written by hand, and grow with his `/grill-with-docs` and `/domain-modeling`** (installed from mattpocock/skills, not copied here). The `glossary` step compares them with the code and only reports ([the glossaries against the code](2026-12-06-glossaries-against-the-code.md)). An `_Avoid_` word is one that the code or the specifications use for the same concept.
- **The map is generated.** `scripts/model.mjs` writes `GLOSSARY-MAP.md` with `scripts/model/glossary.mjs`. A context's line is the first paragraph of its glossary, so the map can't contradict it, and the count of decisions that `docs/model/model.json` lists for the module. The relationships come from the model: the integration events each module emits, the modules whose handlers consume them, and the kind of relationship the context map declares. The `model` step fails when the committed map differs, and when a module has no `GLOSSARY.md`.
- **The skills read in his order.** `refine` and `propose` read `GLOSSARY-MAP.md`, then the glossary of each context the issue touches, then the decisions whose `modules` or `scope` cover that area, then the generated facts (`docs/model/model.json`, `docs/contracts/`), then the code. They use the glossary's terms, flag a decision they contradict instead of overriding it, and note a missing term as a gap for `/domain-modeling`.
- **One rule of the Markdown lint bends for the format.** `no-hard-wrapped-prose` keeps a paragraph on one line. His format puts a term, its definition and its `_Avoid_:` line on consecutive lines, so in a file named `GLOSSARY.md`, and for those two or three lines only, the rule lets it pass (`.markdownlint-rules.cjs`). Vale lints the glossaries like any other document.

## The difference from his convention

Decisions stay in `docs/decisions/<date>-<id>.md`, with this repository's frontmatter, instead of `docs/adr/NNNN-<slug>.md`. The steps enforce them: `enforced-by` names the steps that fail when a decision is broken, and `scope` and `modules` say which code a decision covers, which `scripts/check-decisions.mjs --for` and the model read. The skills read them where his skills would read `docs/adr/`.

## Left out, and the signal that brings each back

- **A queryable index of the model.** Not while `docs/model/model.json` fits in one read: it is about 22 KB today. The signal is the file passing 200 KB, or the health signal `ci.step.model` passing 300 seconds on the CI runner (between 70 and 120 in the last builds).
- **A code graph.** Not while the module level answers where a change belongs. The signal is `refine` or `propose` ending in `gaps` or `blocked` because neither the map nor `docs/model/model.json` names the place inside one module that a change belongs to.
- **An MCP server.** Not while the readers are files and `scripts/ask.mjs`. The signal is a second tool that needs the same query the first one already makes.

## Consequences

- A new module needs its `GLOSSARY.md` before `node scripts/model.mjs` runs, and a change to a glossary's first paragraph, to an integration event, to a handler or to the context map changes `GLOSSARY-MAP.md`.
- The facts a `CONTEXT.md` gave about one module are in `docs/model/model.json` (its endpoints, events, handlers, tables, relationships and decisions) and in `node scripts/ask.mjs events <module>`.
- Where the code calls a concept by another word, the glossary keeps one term and lists the others under `_Avoid_`, and renaming the code is a change of its own. The first such change made the code say **Item**, **Due date** and **Mail**.
