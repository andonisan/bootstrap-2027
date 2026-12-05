---
name: retro
description: |
  Record what an approved change showed that the plan and the checks missed, or record that there was nothing. Use for "retro on issue 42" or the last step of the issue loop.
---

# Retro

Issue `<n>` is reviewed and about to be published. Record what it showed that nobody expected. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/plan.md` and the diff, `git diff <base>...HEAD`: where what happened differs from what the plan expected.
- `.loop/<n>/verify.json`, `.loop/<n>/review.md` and the records in `.loop/<n>/history/`: what failed, what was rejected and why.

## What makes an entry

Write an entry only for one of these:

- **A bug the checks did not catch,** with the reason they missed it. The reason is the entry. It may be a missing check: say which, since a rule in prose is a wish.
- **A case the plan did not have,** found by running the code.
- **A place where the code already in the repository was right and this change was wrong,** or the reverse.

A summary of the change is not an entry, because the diff is the summary, and neither is a resolution such as "be more careful". When there is nothing to record, end without `retro.md`.

## What it may write

`.loop/<n>/retro.md`, only when there is an entry: a `## Retro` heading, the paragraph, and the line *Written by an agent, not confirmed by a person.*

## Evidence

The retro doesn't run a command.

## End

```bash
node scripts/loop/done.mjs retro <n> next --propose issue-comment=.loop/<n>/retro.md
node scripts/loop/done.mjs retro <n> next --reason "Nothing to add: <why>"
```
