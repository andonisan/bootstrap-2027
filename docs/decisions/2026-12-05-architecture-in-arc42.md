---
id: architecture-in-arc42
title: "ARCHITECTURE.md moves to the arc42 sections and links the generated views"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: architecture-is-goals-and-pointers
enforced-by: [markdown, prose, modules-diagram]
scope: [ARCHITECTURE.md]
modules: []
tags: [architecture, docs]
---

# ARCHITECTURE.md moves to the arc42 sections and links the generated views

Superseded by [ARCHITECTURE.md lists the goals and points to every other source](2026-12-09-architecture-is-goals-and-pointers.md): the twelve sections, the generated tables and their step are gone.

## Context

`ARCHITECTURE.md` grew one section per milestone: projects, modules, events, layers, analyzers, web, observability, the pipeline and the issue loop. It answers how the app is built. It says little about why, what quality the app aims for, or what is still a risk. That knowledge is in the decisions and in `docs/chaos.md`. With the model of milestone 6, the context map, the event flow and the C4 views are generated files, and a copy of them in the page would drift.

## Decision

- **`ARCHITECTURE.md` follows the twelve arc42 sections.** It keeps every fact of the page it replaced, with the projects, layers, analyzers and pipeline tables as they are. Each quality scenario lists the test that proves it, from `docs/chaos.md`. Each risk lists the decision that records it.
- **Generated views are linked, never copied.** The page points at `docs/model/context-map.mmd`, `docs/model/events.mmd`, `docs/architecture/model.c4` and `docs/catalog/`. The modules diagram is embedded between its markers, as before, since `modules-diagram` checks that copy.
- **A table that restates the code is generated.** Since 2026-12-08 the tables of projects, analyzers, deployment resources, decisions and checks sit between markers too, written by `scripts/architecture-tables.mjs` from `Bootstrap.slnx` and each project's `Description`, `Rules.cs` and the analyzer release files, `docs/model/model.json`, the decisions' frontmatter and `node scripts/verify.mjs --list`. The `architecture-tables` step fails when one differs. The prose around a table explains it and does not repeat it.

## Consequences

- The page is longer, and a reader who wants only the module rules goes straight to section 5.
- A new fact has an obvious home: a quality scenario goes in section 10 with its test, and a risk in section 11 with its decision.
