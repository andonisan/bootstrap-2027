---
id: architecture-is-goals-and-pointers
title: "ARCHITECTURE.md lists the goals and points to every other source"
status: accepted
date: 2026-12-09
supersedes: [architecture-in-arc42]
superseded-by: null
enforced-by: [agent-text, markdown, modules-diagram]
scope: [ARCHITECTURE.md, quality.config.json, scripts/modules-diagram.mjs, scripts/verify.mjs]
modules: []
tags: [architecture, docs, agents]
---

# ARCHITECTURE.md lists the goals and points to every other source

## Context

`ARCHITECTURE.md` was 67 KB in twelve arc42 sections. An inventory on 2026-12-09 classed its bytes: 53 % written by a generator, 28 % a restatement of a file or a decision, 10 % a description of a check or something a check could hold, 7 % links and headings, and under 2 % judgement that lives nowhere else, which is the quality goals and the stakeholders. A pair of citations pointed at a decision that did not say what the sentence said, and one link led to a deleted file.

The trials in `tools/agent-text-eval/REPORT.md` asked whether an agent uses the page. The 36 runs of the first four tasks left it unopened. The last trial named it from `AGENTS.md` and from each module's glossary, on a task that crosses two modules: no run followed the pointer, and every run kept the module boundary by reading the contracts and the handler.

## Decision

- **The page keeps the quality goals and the stakeholders.** No file, check or decision says them.
- **Everything else is a table of pointers:** one row per question, with the file or the command that answers it.
- **The generated tables and their step are gone.** `scripts/architecture-tables.mjs` copied the solution, the analyzers, the AppHost resources, the decisions' frontmatter and `node scripts/verify.mjs --list` into the page. Each source is still there, and a copy of it was 36 KB that nobody read.
- **The module diagram lives only in `docs/modules.mmd`.** The `modules-diagram` step checks that file and no copy.
- **The budget of the page is 3.4 KB,** in `agentText` of `quality.config.json`, and only shrinks. The `agent-text` step fails a pointer to a path or a step that does not exist.

## Consequences

- A fact about the architecture has one home, its source. A reader who wants the steps to add a module reads the architecture tests that fail without them.
- The quality scenarios and the risks are no longer listed in one place: the scenarios are the tests of `docs/chaos.md`, and each risk is in the decision that records it.
- A person who wants one rendered overview has the site that `node scripts/site.mjs` builds from the same sources.
- The trials used one model and tasks an agent can finish by reading the code around the change. A task that needs a view across the whole system may still want one, and the trial to run then is the one in `tools/agent-text-eval/`.
