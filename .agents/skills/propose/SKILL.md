---
name: propose
description: |
  Turn a ready issue into a short plan and the list of paths the change may touch. The code stays as it is. Use for "propose a plan for issue 42" or the propose step of the issue loop.
---

# Propose

Turn issue `<n>` into a plan that `implement` can follow and `review-diff` can check line by line. Leave the code as it is. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/issue.json`, and `.loop/<n>/body.md` when `refine` wrote one: that file is the ready version of the body.
- `src/Modules/<Name>/CONTEXT.md` of each module the issue names, read before the code. `paths` and `tests` are the folders the plan can name, `used-by`, `depends-on` and `subscribes` are the other modules the change also touches, and `decisions` are the ones to read.
- Then the code the issue touches, enough to name the files. `ARCHITECTURE.md` for the layers and how a module is added, `docs/decisions/` for what was already decided.
- When `.loop/<n>/plan.md` already exists, this is a second pass: read the newer comments on the issue for the reason, and answer it in the new plan.

## What it may write

`.loop/<n>/plan.md`, with these five parts:

```markdown
## Plan

**What changes.** The behaviour before and after, in the issue's words.

**Where.** One line per file or folder that changes, with what changes in it. Tests go next to the code they cover. A change to a published event lists the modules its `CONTEXT.md` names in `used-by`.

**How it is checked.** The tests that will show it works, by project and name, and what each asserts. Leave out `aspire do ci`: verify runs it after implement.

**Merge danger.** One-way or two-way door, and what breaks if it is wrong: a migration that drops data and a published contract are one-way.

**Not in this change.** The nearest thing the issue does not ask for.
```

`.loop/<n>/seam.txt`: the paths the change may touch, one per line, each a path, a folder ending in `/`, or a glob (`*` within a folder, `**` across folders). It lists what **Where** names. A change to an endpoint, an event, a handler or a table also changes the generated files, so list `docs/` and `src/Modules/*/CONTEXT.md`. Verify fails a change that touches a path missing from this list, or that changes an existing test missing from it. When the plan changes an existing test on purpose, list that test file and say why in **Where**.

Each line of the plan is work that `implement` does on this branch. A step that needs the change merged first belongs in the issue, outside the plan.

## Evidence

Proposing writes only inside `.loop/<n>/`. A command you ran to find where something is defined goes in as `--passed "<command>"`.

## End

```bash
node scripts/loop/done.mjs propose <n> next --propose issue-comment=.loop/<n>/plan.md
node scripts/loop/done.mjs propose <n> blocked --reason "<what stops a plan>"
```
