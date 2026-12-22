---
id: verification-report-at-the-head
title: "The verification report is a pull request artifact of the head commit, and evidence of another commit is refused"
status: accepted
date: 2026-12-16
supersedes: []
superseded-by: null
enforced-by: [loop-test, loop-lint, pr-template]
scope: [scripts/verification-report.mjs, "scripts/verification-report/**", ".github/workflows/ci.yml", ".github/pull_request_template.md"]
modules: []
tags: [ci, review]
---

# The verification report is a pull request artifact of the head commit, and evidence of another commit is refused

## Context

The Evidence section of a pull request says what was run and its result. Its author writes it, often before the last push, and nothing ties it to a commit. CI keeps the verdict of every step in `.verify/timings.jsonl`, but only inside the Actions artifacts of a run, which a reviewer has to download and read as JSON. A reviewer could not tell, from the pull request, whether the evidence described the code under review or the code of two pushes earlier.

GitHub added an Artifacts tab to pull requests in December 2026, in public preview. An artifact is a Markdown or HTML document with a name, and each version of it can be tied to a commit (`commit_oid`). `PUT /repos/{owner}/{repo}/pulls/{pull_number}/artifacts/{name}` creates it or replaces the one with the same name, and the list endpoint returns the commit of each artifact.

On a pull request, CI checks out the commit GitHub makes to merge the head into its base, not the head itself. When the branch is on top of its base, as a fast-forward merge needs, that commit has the head's tree.

## Decision

- **CI publishes the verification report.** The `report` job of `ci.yml` runs after both stages, whatever their result, and writes, with `scripts/verification-report.mjs render`, one row per step of `scripts/verify.mjs`: its stage, its verdict, and its time, or "not run". The report states the head, the commit CI tested, and whether their trees are the same. `publish` puts it in the Artifacts tab as `verification report`, tied to the head, and refuses if the pull request closed or its head moved while CI ran.
- **Evidence of a commit that is not the head is refused.** `scripts/verification-report.mjs check <pr>` fails on any artifact of the pull request tied to another commit or to none, on a missing report of the head, on a report whose content is of another commit, and on a report that tested the head merged into a base it is not on. The `report` job runs it after publishing, and it is run once more just before the merge, since a push after CI leaves the report on the old commit.
- **The report is generated.** Its first line is a mark with the head, the tested commit and the tree comparison, which `check` reads. A report written by hand has no mark and is refused.
- **A pull request from a fork does not get a report.** Its token cannot write to the pull request, so the job does not run there, and `check` fails on it until a maintainer publishes one.

## Consequences

- A reviewer opens one tab and sees, for the commit under review, which steps passed, failed, were skipped or did not run, with a link to the run.
- Another artifact, a screenshot or an agent's notes, has to be published again after each push, or the check fails. Old evidence does not stay next to new code.
- The Artifacts tab is a preview, and its API may change. The report is also written to the summary of the run, which does not depend on it.
- `scripts/verification-report/verification-report.test.mjs` tests the report and every reason `check` refuses, with made-up artifacts. `loop-lint` lints the job with actionlint and zizmor.
