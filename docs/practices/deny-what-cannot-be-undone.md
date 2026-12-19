---
id: deny-what-cannot-be-undone
title: "Deny what one mistake cannot undo"
decisions: [agent-settings-deny-and-stop]
rules: []
steps: [agent-settings, loop-test]
---

# Deny what one mistake cannot undo

## Essence

Ask one question of each thing an agent can do: if it gets this wrong once, can it be undone? If not, put it in a deterministic deny rule. A prompt or a sentence in `AGENTS.md` depends on someone reading it.

## The problem it solves here

The repository's checks only tighten, and the files that hold them (`quality.config.json`, `scripts/verify.mjs`, `.github/workflows/ci.yml`) were protected only when a person published the agent's branch. During a session an agent could loosen a floor to turn a step green, or run `git reset --hard` over an afternoon of work. A person who clicks through prompts catches few of those.

## Sketch

```json
"deny": [
  "Edit(/quality.config.json)",
  "Edit(/scripts/verify.mjs)",
  "Bash(git * --hard*)",
  "Bash(gh pr merge *)"
]
```

The rules are in [`.claude/settings.json`](../../.claude/settings.json). The files they cover come from `PROTECTED` in [`publish.mjs`](../../scripts/loop/publish.mjs), and the commands from `IRREVERSIBLE` in [`check-agent-settings.mjs`](../../scripts/check-agent-settings.mjs).

## The cost

A person changes a protected file or runs a denied command by hand. A deny rule on a command matches its words, so a command written another way can get past it: the rule lowers the risk, and CI and the publish step stay the gate.

## The signal that it is missing

"The agent tweaked the threshold and the build went green." Work lost to a reset nobody asked for. A pull request merged by the agent that wrote it.

## When not to apply it

For what is cheap to undo, such as editing source code on a branch: a deny there only slows the work, and the checks catch the mistake.

## What enforces it

- `agent-settings` fails when a protected file has no Edit deny rule, when a rule covers a file that is not protected or covers nothing, and when a command of `IRREVERSIBLE` is missing.
- `loop-test` runs `scripts/check-agent-settings.test.mjs`, and the publish test that refuses a branch changing `.claude/settings.json` or the hook.

## Where it comes from

Lydia Hallie, ["Rethinking Claude Code best practices"](https://claude.dev/blog/rethinking-claude-code-best-practices/), on deny rules for what cannot be undone.

## Decision

[The agent's settings deny what cannot be undone, and its Stop hook runs the checks](../decisions/2026-12-19-agent-settings-deny-and-stop.md).
