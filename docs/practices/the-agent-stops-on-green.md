---
id: the-agent-stops-on-green
title: "The agent stops on green"
decisions: [agent-settings-deny-and-stop]
rules: []
steps: [agent-settings, loop-test]
---

# The agent stops on green

## Essence

Whether the checks pass is a script's verdict, not the agent's claim. A Stop hook runs the checks that cover what the agent changed and sends it back while one fails.

## The problem it solves here

An agent can finish a session saying that the tests pass when it never ran them, or ran the wrong ones. Here a change to `apps/web` has to pass `web-lint`, `web-typecheck` and `web-test` before the agent stops, and a change to `src/` has to pass `api-build` and `test-unit-small`.

## Sketch

```js
export const STEPS_FOR = [
  [/^apps\/web\//, ['web-lint', 'web-typecheck', 'web-test']],
  [/^(src|tests)\/|\.(cs|csproj|props|targets)$/, ['api-build', 'test-unit-small']],
];
```

The hook is [`scripts/agent/stop.mjs`](../../scripts/agent/stop.mjs), set in [`.claude/settings.json`](../../.claude/settings.json). Exit 2 sends the failing step's output back to the agent, and exit 0 lets it stop.

## The cost

The agent's last turn waits for the steps: seconds for the docs, minutes for a .NET build. After three blocks in a row the hook lets the agent stop and tells the person which step fails, so a step that cannot pass on that machine does not loop forever.

## The signal that it is missing

"The agent said the tests pass." A pull request whose first CI run is red on something the agent's own session could have run.

## When not to apply it

For a session that doesn't change a file: the hook finds an empty list of changed paths and runs nothing. For the full suite, which CI runs: the hook runs only the steps that cover what changed, to stay quick.

## What enforces it

- `agent-settings` fails when the Stop hook does not run `scripts/agent/stop.mjs`.
- `loop-test` runs `scripts/agent/stop.test.mjs`: against a fixture repository, the hook blocks with exit 2 and the failing step, lets the agent stop when nothing changed or the steps pass, and gives up after three blocks.

## Where it comes from

Lydia Hallie, ["Rethinking Claude Code best practices"](https://claude.dev/blog/rethinking-claude-code-best-practices/), on Stop hooks and their exit codes.

## Decision

[The agent's settings deny what cannot be undone, and its Stop hook runs the checks](../decisions/2026-12-19-agent-settings-deny-and-stop.md).
