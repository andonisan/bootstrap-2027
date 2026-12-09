---
id: agent-text-proven-by-ablation
title: "Text for agents needs an ablation that shows a higher score"
status: accepted
date: 2026-12-08
supersedes: []
superseded-by: null
enforced-by: [agent-text, loop-test, test-architecture]
scope: [AGENTS.md, CLAUDE.md, quality.config.json, scripts/check-agent-text.mjs, "scripts/agent-text/**", scripts/loop/stages.mjs, scripts/loop/done.mjs, "tools/agent-text-eval/**", tests/Bootstrap.ArchitectureTests/UseCaseTests.cs]
modules: []
tags: [agents, docs, checks]
---

# Text for agents needs an ablation that shows a higher score

## Context

`AGENTS.md` was 17 KB, seven skills and their slash commands were 27 KB more, and `ARCHITECTURE.md` held 37 KB written by hand. An inventory classed most of it as a copy of the code or as rules a step already enforces. Nobody had measured whether an agent did better with it.

On 2026-12-08 an ablation ran two tasks in three fresh clones for each of three commits that differed only in Markdown: everything (A), a minimal root file plus the long-form docs (B), and the minimal root file alone (C). The rule to prune was written and committed first (`tools/agent-text-eval/PREREGISTRATION.md`). A, B and C each scored 19.5 of 20. No agent opened `ARCHITECTURE.md`, `DESIGN.md`, `docs/chaos.md` or a decision. One run opened one practice sheet. The scorecard is in `tools/agent-text-eval/REPORT.md`.

## Decision

- **`AGENTS.md` holds what no check can hold, in 1.3 KB at most.** `CLAUDE.md` imports it, so the agents that read only that file get it too.
- **The skills and the slash commands are gone.** Each stage of the issue loop has a contract in `scripts/loop/stages.mjs`, printed by `node scripts/loop/done.mjs <stage> --help`, and `done.mjs` refuses a record whose stage did not write what the contract asks.
- **The text has a budget that only shrinks:** `agentText` in `quality.config.json`. A path, a step or an analyzer rule that the text cites has to exist.
- **A failure the ablation showed becomes a test, never a paragraph.** A seeded change that renamed a list in bulk and wrote its own validation rule passed every check, so two architecture tests now fail it.
- **Decisions and practice sheets stay.** They are records for people, their frontmatter is data that steps read, and no instruction sends an agent through them.

## Consequences

- An agent that needs a rule meets it as a failing step, with the rule's id and its practice sheet in the message.
- A new instruction for agents has to fit the budget or replace another. Before adding it, look for the check that could enforce it.
- The ablation covered a use case and a review. `refine`, `propose` and `retro` were removed on the same verdict without a task of their own. Their contracts kept what each stage writes and how it ends.
- With three runs per condition the ablation detects a difference of two points and misses a smaller one.
