---
id: excuses-answered-by-their-gate
title: "Each excuse for skipping a stage's work is answered by the gate that refuses it"
status: accepted
date: 2026-12-15
supersedes: []
superseded-by: null
enforced-by: [loop-test]
scope: [scripts/loop/excuses.mjs, scripts/loop/done.mjs, scripts/loop/stages.mjs, scripts/loop/loop.test.mjs]
modules: []
tags: [agents, loop, checks]
---

# Each excuse for skipping a stage's work is answered by the gate that refuses it

## Context

Agent skill packs such as Addy Osmani's `agent-skills` end each skill with a table of common rationalizations: the excuse an agent gives for skipping the spec, the test or the review, and the answer to it. The table is Markdown in the skill. A model reads it when the skill loads, if at all, and gives the excuse much later, when the table is far back in its context.

Here the skills are gone. Each stage of the issue loop has a contract in `scripts/loop/stages.mjs`, and `done.mjs` refuses a record whose stage did not write what the contract asks ([agent text proven by ablation](2026-12-08-agent-text-proven-by-ablation.md)). A new paragraph in a stage's `--help` is text that every run pays for, and adding one needs an ablation that shows a higher score.

## Decision

- **The excuses are data.** `scripts/loop/excuses.mjs` lists, for each stage, the excuse, its answer, and the gate that refuses it: the stage's own contract, a check of `scripts/check-change.mjs`, or a step of `aspire do ci`.
- **The answer arrives with the refusal.** When `done.mjs` refuses a record, it prints the answer of every excuse whose gate matched one of its problems. A stage's `--help` stays as it was, so a run that writes what its contract asks pays for none of this text.
- **The rows have tests.** `loop-test` acts out each excuse that a contract answers and asserts that `done.mjs` refuses it and prints its answer. It asserts that every step and change check a row names exists, and that every stage has at least one excuse with a gate.
- **An excuse without a gate says why.** Its row states the reason instead of a gate, like `unenforced-reason` in a decision. At most one row in five can be like that.
- **`node scripts/loop/done.mjs --excuses`** prints the whole table, as Markdown, for a person.

## Consequences

- A new row needs a gate that refuses it, or a test fails. An excuse nobody can refuse yet is a finding, written down with its reason.
- Changing what a contract checks can leave a row without a match. The acted-out case then fails.
- `done.mjs` prints the answer only after the agent acted on the excuse. An excuse that a check cannot see, such as trusting generated code, stays out of every run.
