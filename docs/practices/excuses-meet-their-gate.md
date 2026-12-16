---
id: excuses-meet-their-gate
title: "An excuse for skipping a step meets the gate that refuses it"
decisions: [excuses-answered-by-their-gate]
rules: []
steps: [loop-test]
---

# An excuse for skipping a step meets the gate that refuses it

## Essence

Write down the excuses an agent gives for skipping a plan, a test or a review, each with its answer. Then bind every answer to a check that fails when the excuse is acted on, and print the answer with that failure.

## The problem it solves here

A table of rationalizations in a skill is advice: the model reads it at the start of a task, if at all, and gives the excuse later. Without a gate, three excuses pass the issue loop. A build stage says it "tested it by hand", a review says it found nothing because the checks are green, and a retro writes a summary. Each now fails `done.mjs`, and the failure says which excuse it was and what to do instead.

## Sketch

```js
{
  stage: 'implement', excuse: 'I tested it by hand.',
  answer: 'A manual run leaves nothing behind for the next change. Record the build and the steps you ran with --passed.',
  gate: { contract: /^no --passed evidence/ },
}
```

The rows are in [`excuses.mjs`](../../scripts/loop/excuses.mjs), and `node scripts/loop/done.mjs --excuses` prints them as a table.

## The cost

Each row needs a case in `loop.test.mjs` that acts the excuse out. When a contract changes the words of a problem, the row's pattern has to follow.

## The signal that it is missing

An instructions file grows a list of "do not say X" after each incident, and reviews keep finding the same skipped step.

## When not to apply it

For an excuse no script can see, such as "an agent wrote it, so it is probably fine". Record it with its reason, and leave it out of the text an agent reads: without a gate it is only advice again.

## What enforces it

- `loop-test` fails a row whose step or change check does not exist, a row a contract answers without a case that acts it out, a case `done.mjs` does not refuse or that does not print the answer, and a stage without an excuse a gate refuses.

## Where it comes from

Addy Osmani, the "Common Rationalizations" tables of [agent-skills](https://github.com/addyosmani/agent-skills).

## Decision

[Each excuse for skipping a stage's work is answered by the gate that refuses it](../decisions/2026-12-15-excuses-answered-by-their-gate.md).
