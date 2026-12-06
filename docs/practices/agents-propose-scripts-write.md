---
id: agents-propose-scripts-write
title: "Agents propose, scripts write"
decisions: [issue-loop-on-conductor]
rules: []
steps: [loop-lint, loop-test, change-checks, pr-template]
---

# Agents propose, scripts write

## Essence

An agent in the issue loop writes Markdown in `.loop/<n>/` and ends with a done record checked against a schema. Only a script, run by a person with their own credential, writes to the tracker or pushes. Whether the checks passed is a script's verdict.

## The problem it solves here

An agent with the tracker's credential can post, push or merge on the strength of text it read in an issue. Here `scripts/loop/run.mjs` starts the agents without that credential, and `scripts/loop/publish.mjs` prints what it would publish and runs it only with `--apply`. It refuses a branch that changes the files that judge the loop.

## Sketch

```bash
node scripts/loop/done.mjs propose 42 next --propose issue-comment=.loop/42/plan.md
node scripts/loop/publish.mjs 42 --apply
```

The skills are in [`.agents/skills/`](../../.agents/skills/), the rules for all of them in [`.agents/README.md`](../../.agents/README.md), and the schema in [`done.v1.json`](../../.agents/schemas/done.v1.json).

## The cost

A person has to run the publish step. Running the agents needs a model provider and its login, which the repository does not pin.

## The signal that it is missing

Agents with write tokens. "The agent said the tests pass." Issues edited by a bot with no record of why.

## When not to apply it

For a local, throwaway experiment that never touches a shared tracker or branch, the ceremony costs more than it protects.

## What enforces it

- `loop-lint` lints the flow, the schemas and the example records, and checks that each skill has its slash command.
- `loop-test` runs the loop's scripts against fixtures.
- `change-checks` finds a test lost or skipped against the base. `pr-template` checks the pull request's sections.

## Where it comes from

Birgitta Böckeler, ["Harness engineering"](https://martinfowler.com/articles/exploring-gen-ai/harness-engineering-memo.html). Lauren Tan, ["Prove it works"](https://github.com/poteto/plugins/blob/main/pstack/skills/principle-prove-it-works/SKILL.md).

## Decision

[The issue loop runs on Conductor, and agents only propose](../decisions/2026-12-05-issue-loop-on-conductor.md).
