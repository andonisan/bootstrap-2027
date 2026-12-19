---
id: agent-settings-deny-and-stop
title: "The agent's settings deny what cannot be undone, and its Stop hook runs the checks"
status: accepted
date: 2026-12-19
supersedes: []
superseded-by: null
enforced-by: [agent-settings, loop-test]
scope: [".claude/settings.json", scripts/check-agent-settings.mjs, "scripts/agent/**", scripts/loop/publish.mjs]
modules: []
tags: [agents, checks, security]
---

# The agent's settings deny what cannot be undone, and its Stop hook runs the checks

## Context

The repository told an agent two things only in prose: fix the code, never the check, and do not merge. `scripts/loop/publish.mjs` already refused a branch that changes the files that judge a change (`PROTECTED`), but only when a person publishes, after the agent has finished. An agent could edit `quality.config.json` or `scripts/verify.mjs` during a session, run `git reset --hard` over work, or finish while a step was red and say that it passed. A person who approves prompts one by one misses some of them.

## Decision

- **A mistake that cannot be undone is denied, not asked.** `.claude/settings.json` denies an edit to every tracked file in `PROTECTED`, and the git and gh commands in `IRREVERSIBLE` of `scripts/check-agent-settings.mjs`: a hard reset, a forced push, `git clean`, discarding changes, dropping a stash, deleting a branch, and a merge. Claude Code applies a deny rule before any allow rule and before the auto mode classifier.
- **`PROTECTED` stays the one list of what a person changes.** The Edit deny rules must cover each of its tracked files and nothing else. `scripts/agent/` and `scripts/check-agent-settings.mjs` join it, so the agent cannot edit its own hook or the check of its settings.
- **The agent does not stop while a check of what it changed fails.** The Stop hook, `scripts/agent/stop.mjs`, reads the paths changed against the merge base, runs the steps those paths need with `node scripts/verify.mjs --step`, and exits 2 with the failing step's output. The agent then tries again. After three blocks in a row it lets the agent stop and tells the person which step still fails.

## Consequences

- A session ends green on the steps that cover what it changed, or a person hears why not. CI still runs every step on every push. The hook runs only the steps that cover the changed paths.
- An Edit deny rule does not cover a write from a shell command, such as `perl -pi`. `publish.mjs` and `change-checks` still refuse that change later.
- A Bash deny rule matches the words of the command. A command written another way, such as through `bash -c`, can get past it. These rules lower the risk and do not remove it.
- A person who needs to change a protected file or run a denied command does it by hand, outside the agent.
- `agent-settings` fails when a protected file has no Edit deny rule, when a rule covers a file that is not protected or covers nothing, when an irreversible command is missing, and when the Stop hook does not run `scripts/agent/stop.mjs`. `loop-test` runs the tests of the check and of the hook against a fixture repository.
