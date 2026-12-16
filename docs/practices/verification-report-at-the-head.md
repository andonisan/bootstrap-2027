---
id: verification-report-at-the-head
title: "Evidence is of the head commit, or it is not evidence"
decisions: [verification-report-at-the-head]
rules: []
steps: [loop-test, loop-lint, pr-template]
---

# Evidence is of the head commit, or it is not evidence

## Essence

CI writes the verdict of every check into a report, publishes it on the pull request, and ties it to the commit it tested. The review accepts only evidence tied to the head commit, so a report, a screenshot or a note from before the last push does not count.

## The problem it solves here

A pull request body says "tests pass", written before a fix that came three pushes later, and the reviewer merges on that sentence. Here `check` says `"verification report" describes commit 1a2b3c4, not the head 5d6e7f8`, and the merge waits for CI to publish a report of the head.

## Sketch

```bash
node scripts/verification-report.mjs check 42
```

The script is [`verification-report.mjs`](../../scripts/verification-report.mjs), and the job that publishes the report is `report` in [`ci.yml`](../../.github/workflows/ci.yml).

## The cost

One more job in CI, a minute or less. Other artifacts, such as screenshots, have to be published again after each push. The Artifacts tab is a preview, so the API under the script may change.

## The signal that it is missing

Evidence sections without a commit id, reviewers who download a zip from the Actions tab to learn which steps ran, and a green check next to a screenshot of an older version of the page.

## When not to apply it

In a repository where nobody publishes anything on a pull request beyond the checks of CI, the status of each check is already tied to the head.

## What enforces it

- `loop-test` runs `scripts/verification-report/verification-report.test.mjs`: the counts and rows of the report, and every reason `check` refuses an artifact.
- `loop-lint` lints the `report` job of `ci.yml` with actionlint and zizmor.
- `pr-template` keeps the line of the Evidence section that points to the report.

## Where it comes from

GitHub's pull request artifacts, in public preview from 15 December 2026 ([Pull request artifacts are now in public preview](https://blog.github.com/changelog/2026-12-15-pull-request-artifacts-public-preview/)), and the sample recipes that refuse to publish when the head moves during generation ([pr-artifacts-getting-started](https://github.com/github/pr-artifacts-getting-started)).

## Decision

[The verification report is a pull request artifact of the head commit, and evidence of another commit is refused](../decisions/2026-12-16-verification-report-at-the-head.md).
