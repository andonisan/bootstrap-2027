---
name: review-diff
description: |
  Review a branch's diff against its issue and plan once verify is green. Ends with approved, or rejected with one finding per file and line. Use for "review the diff of issue 42" or the review step of the issue loop.
---

# Review the diff

The checks are already green. The review judges whether the diff does what the plan says, whether the plan does what the issue asks, and whether the diff stays within the plan. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/issue.json` (and `body.md`), `.loop/<n>/plan.md` and `.loop/<n>/seam.txt`.
- The diff against the base, `git diff <base>...HEAD`, and `git log <base>..HEAD` for the commits and the reasons they give.
- `.loop/<n>/verify.json`: what verify ran and what the change checks found. Cite it when it shows the diff doing what the plan rules out.
- `.loop/<n>/review.md` from an earlier round, if any: check that each finding was answered.

## What counts as a finding

A finding is something the author would have to change, with its file and line:

- A line of the plan the diff does not do. Each one is its own finding, whatever the reason.
- A changed file the plan does not mention, without a commit that says why.
- A test that does not test what its name says, or behaviour from **How it is checked** with no test.
- Code that breaks what the repository already does, read from the diff and the files around it.
- A rule of `AGENTS.md` broken: a piece without its check, a module that reaches into another, a threshold loosened.

Taste is not a finding. A thing the plan leaves out on purpose, and says so, is not a finding either.

## What it may write

`.loop/<n>/review.md`: one item per finding, each with `file:line`, what is wrong and what would fix it. With no findings, one line that says so. It is a comment, never an approval: approving a pull request is a person's act. Leave the code as it is.

## Evidence

A command you ran to check a finding, such as one test, goes in as `--passed` or `--failed`.

## End

```bash
node scripts/loop/done.mjs review-diff <n> approved --propose review-comment=.loop/<n>/review.md
node scripts/loop/done.mjs review-diff <n> rejected --problem "<file:line: finding>"... --propose review-comment=.loop/<n>/review.md
```

The loop sends a rejected branch back to `implement` twice at most, then stops for a person.
