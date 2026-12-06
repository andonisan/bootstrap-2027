---
id: a-piece-enters-with-its-check
title: "A piece enters with its check"
decisions: [start-from-scratch, decisions-with-frontmatter]
rules: []
steps: [decisions, practices]
---

# A piece enters with its check

## Essence

Each addition to the repository comes with the step of `aspire do ci` that fails when it breaks. A rule written only in prose is a wish.

## The problem it solves here

The earlier bootstrap brought practices from a template, and many of them were only written down. Taking them out one by one left comments and tooling that still assumed them. This repository started from an empty history and brought over the practices that held up in use, one at a time, each with its check. A decision lists its enforcing steps in `enforced-by`, and a practice sheet lists its rules and steps.

## Sketch

```text
a practice  ->  a sheet in docs/practices/  +  a rule or a step  +  a decision with enforced-by
```

The steps are in [`verify.mjs`](../../scripts/verify.mjs), and the rule is the first one in [`AGENTS.md`](../../AGENTS.md).

## The cost

Each new idea costs its check, which is often more work than the idea. Some things cannot be checked: a choice of framework, or history.

## The signal that it is missing

A CONTRIBUTING file full of "please". Review comments that repeat the same rule.

## When not to apply it

When a check would cost more than the mistake it prevents, write the practice down and say in its `unenforced-reason` that nothing checks it. That is a finding to revisit.

## What enforces it

- `decisions` fails on an accepted decision with neither `enforced-by` nor `unenforced-reason`.
- `practices` fails on a sheet with neither rules nor steps nor `unenforced-reason`.

## Where it comes from

Lauren Tan, ["Encode lessons in structure"](https://github.com/poteto/plugins/blob/main/pstack/skills/principle-encode-lessons-in-structure/SKILL.md).

## Decision

[Start from scratch with the practices of an earlier bootstrap](../decisions/2026-12-05-start-from-scratch.md), and [decisions have frontmatter](../decisions/2026-12-05-decisions-with-frontmatter.md).
