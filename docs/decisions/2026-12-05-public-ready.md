---
id: public-ready
title: "The repository is checked as ready to be public, under the MIT license"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: []
unenforced-reason: "step public-ready is proposed in docs/integration/hito-7.md"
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
- `--identities` also looks for the names in every author and committer of the history. It is not part of the default run, because the history fails it today: its commits contain an address that contains one of the listed names.

## Consequences

- The check passes on the tree today with the default run.
- Before the repository is made public, the owner decides about the history's identities: rewrite them (`git filter-repo --mailbox-map`) or publish a fresh repository with one first commit. Then `--identities` becomes part of the step.
- A new name goes in `scripts/public-ready/config.json`. The check then looks for it everywhere else.
