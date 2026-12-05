---
id: architecture-in-arc42
title: "ARCHITECTURE.md moves to the arc42 sections and links the generated views"
status: proposed
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [markdown, prose]
scope: [docs/architecture/ARCHITECTURE.arc42.md]
modules: []
tags: [architecture, docs]
---

# ARCHITECTURE.md moves to the arc42 sections and links the generated views

## Context

`ARCHITECTURE.md` grew one section per milestone: projects, modules, events, layers, analyzers, web, observability, the pipeline and the issue loop. It answers how the app is built. It says little about why, what quality the app aims for, or what is still a risk. That knowledge is in the decisions and in `docs/chaos.md`. With the model of milestone 6, the context map, the event flow and the C4 views are generated files, and a copy of them in the page would drift.

## Decision

- **`docs/architecture/ARCHITECTURE.arc42.md` is the proposed replacement,** in the twelve arc42 sections. It keeps every fact of `ARCHITECTURE.md`, with the projects, layers, analyzers and pipeline tables as they are. Each quality scenario lists the test that proves it, from `docs/chaos.md`. Each risk lists the decision that records it.
- **Generated views are linked, never copied.** The page points at `docs/model/context-map.mmd`, `docs/model/events.mmd`, `docs/architecture/model.c4` and `docs/catalog/`. The modules diagram is embedded between its markers, as before, since `modules-diagram` checks that copy.
- **It is a proposal until it replaces the file.** `ARCHITECTURE.md` is a shared file, and the swap is a step in `docs/integration/hito-6.md`: copy the page over `ARCHITECTURE.md`, then delete it. Until then `markdown` and `prose` check it, and `modules-diagram` doesn't see its copy of the diagram.

## Consequences

- The page is longer, and a reader who wants only the module rules goes straight to section 5.
- A new fact has an obvious home: a quality scenario goes in section 10 with its test, and a risk in section 11 with its decision.
- Until the swap, a change to the modules diagram has to be copied into this page by hand, or the swap brings in a stale diagram that `modules-diagram` then fails on.
