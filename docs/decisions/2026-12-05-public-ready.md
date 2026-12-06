---
id: public-ready
title: "The repository is checked as ready to be public, under the MIT license"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [public-ready, loop-test]
scope: [LICENSE, README.md, scripts/check-public-ready.mjs, "scripts/public-ready/**"]
modules: []
tags: [security]
---

# The repository is checked as ready to be public, under the MIT license

## Context

The repository is private and will be made public. Once public, every file and every commit of its history can be read and copied, and a mistake cannot be taken back. A secret in an old commit, a name that must not appear, or no license at all are each found by a command, so they get a check, and the check runs before anyone flips the setting.

## Decision

- The license is MIT, with `Copyright (c) 2026 Andoni Santamaria`, in `LICENSE`, and the README says so. The owner chose it so that people may use the code however they want. MIT-0 and the Unlicense would drop even the attribution. MIT was chosen as the license people already know.
- `scripts/check-public-ready.mjs` fails when there is no license file, when the README has no line about the license, when a name listed in `scripts/public-ready/config.json` appears in a tracked file, a tracked path or any commit message (a space in a name also matches none, a dot, a dash or an underscore), or when gitleaks finds a secret in any commit of any ref (`gitleaks git --log-opts=--all`). gitleaks runs as the CLI when installed, else in its pinned container, else the check prints SKIP with the reason.
- The names are listed in that one file, which the check skips. Nothing else may contain them.
- `--identities` also looks for the names in every author, committer and tagger of the history. The `public-ready` step runs with it.

## Consequences

- The check passes on the tree today with the default run.
- The history's first commits were signed with a work address that contains one of the listed names. On 5 December 2026 the owner had the history rewritten to a personal address, with its tags, and `--identities` became part of the step.
- A new name goes in `scripts/public-ready/config.json`. The check then looks for it everywhere else.
- A name matches case-insensitively, and a space in it also matches an empty gap, a dot, a dash or an underscore. The matcher compares characters and doesn't build a RegExp from the name. A name with regular-expression characters matches as written.
