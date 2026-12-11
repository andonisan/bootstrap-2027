---
id: public-ready-before-public
title: "A check before the repository goes public"
decisions: [public-ready, pull-request-merge-is-not-history]
rules: []
steps: [public-ready]
---

# A check before the repository goes public

## Essence

Before the repository is public, and on every change after, a check looks for a license, names that must not appear, and secrets in the whole history.

## The problem it solves here

Once public, every file and every commit can be read and copied, and a mistake cannot be taken back. The history's first commits were signed with a work address that held a listed name. The check found it, and the owner had the history rewritten before the repository went public.

## Sketch

```bash
node scripts/check-public-ready.mjs --identities   # license, names in files, paths, messages and identities, gitleaks over every ref
```

The check is [`check-public-ready.mjs`](../../scripts/check-public-ready.mjs), with the names in [`config.json`](../../scripts/public-ready/config.json), the one file the check skips.

## The cost

A new name to keep out is one line, and then nothing else may contain it, quotes and examples included.

## The signal that it is missing

A secret found in a public repository's history by someone else. A company name in a commit message of an open-source project.

## When not to apply it

For a repository that will never be public, the license part is moot. The secrets part still applies.

## What enforces it

`public-ready` runs the check with `--identities` on every change. On a pull request it skips the merge commit GitHub makes, whose author is the login that opened the pull request.

## Where it comes from

This repository's own check, written before it was made public. The rankings of readings it was built on have no source on it.

## Decision

- [The repository is checked as ready to be public, under the MIT license](../decisions/2026-12-05-public-ready.md).
- [The merge commit GitHub makes for a pull request is not checked as history](../decisions/2026-12-11-pull-request-merge-is-not-history.md).
