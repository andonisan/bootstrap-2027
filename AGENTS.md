# AGENTS.md

How to work in this repository, for people and for agents alike. This file is an index: each rule lives in one place and is linked from here.

## What this is

`bootstrap-2027` is a working app, Bootstrap: task lists (`Todos`) whose changes notify people through an outbox (`Notifications`). It is meant to be copied to start a new repository. The year is in the repository name only; namespaces are `Bootstrap.*`.

## Commands

```bash
mise install      # every tool, pinned in mise.toml
aspire start      # the whole app, with its dashboard
aspire do ci      # every check, in parallel; what must pass before a merge
aspire do <step>  # one check; aspire do --list-steps lists them
```

Before calling a change done: `aspire do ci` is green.

## Rules

- **A piece enters with its check.** Nothing is added to the repository without the step in `aspire do ci` that keeps it honest. A rule that only lives in prose is a wish.
- **Warnings are errors**, from the first commit. Analyzer rules are curated in one file; a suppression carries its reason on the same line.
- **The checks only tighten.** A threshold, a floor or a baseline is never loosened to go green.
- **Modules talk through events.** A module never references another module's internals; it publishes an integration event through its outbox, and the other module reacts.
- **The module for tasks is `Todos`, not `Tasks`**, which would clash with `System.Threading.Tasks`.
- **No dependency on a company platform.** Everything here is this repository's own or a public open-source package.
- **Commits and comments in Spanish; code, docs and identifiers in English.**

## Where things are

| For | Look at |
| --- | --- |
| Why the repository is the way it is | `docs/decisions/` |
| The tools and their versions | `mise.toml`, `global.json` |
