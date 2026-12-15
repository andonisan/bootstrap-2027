---
id: pull-request-merge-is-not-history
title: "The merge commit GitHub makes for a pull request is not checked as history"
status: accepted
date: 2026-12-11
supersedes: []
superseded-by: null
enforced-by: [public-ready, loop-test]
scope: [scripts/check-public-ready.mjs, "scripts/public-ready/**"]
modules: []
tags: [security]
---

# The merge commit GitHub makes for a pull request is not checked as history

## Context

On a pull request, CI checks out the commit GitHub makes to merge the branch into `main`. GitHub writes that commit with the login of the account that opened the pull request. `public-ready --identities` reads every author and committer of the history, so a login with a listed name in it fails the step on every pull request that account opens, whatever the change. The commits of the branch had clean identities.

## Decision

- **`--identities` skips that one commit.** When `GITHUB_EVENT_NAME` is a pull request event and `HEAD` has two parents, `HEAD` is the merge GitHub made, and its author and committer are not read. Every other commit of every ref still is, and so is the message of that merge.
- **A pull request reaches `main` with clean identities.** A merge from the GitHub web, squash and rebase included, writes the profile of whoever merges as a committer, so that profile has a personal name and commit address, or the merge is a fast-forward push from a laptop. A push to `main` runs the step with every commit read.

## Consequences

- A pull request opened from any account passes `public-ready` when its own commits are clean.
- On 2026-12-15 a rebase merge from the web put the login in `main` as the committer of three commits, and the push to `main` failed `public-ready`. The owner had those three committers rewritten to the personal address. That is the check doing its job.
- `scripts/public-ready/check-public-ready.test.mjs` builds a merge and checks it is skipped only on a pull request event and only while it is `HEAD`.
