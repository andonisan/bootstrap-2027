---
name: refine
description: |
  Take an issue to the Definition of Ready. The code stays as it is. Ends with ready, or with gaps that only the issue's author can close. Use for "refine issue 42" or the refine step of the issue loop.
---

# Refine

Take issue `<n>` to the Definition of Ready. Leave the code as it is: changing it is the job of `implement`. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/issue.json`: the issue body, labels and comments. If it is missing, run `node scripts/loop/context.mjs <n>` when you have a tracker credential. Inside the loop you have none, and a missing file ends the run as `blocked`.
- `src/Modules/<Name>/CONTEXT.md` of each module the issue names, read before the code. It is generated from the code. Its frontmatter lists the module's folders, endpoints, events, handlers, neighbours and decisions.
- Then the code the issue would touch, and `AGENTS.md` and `ARCHITECTURE.md` for a web slice or a kind of change that a `CONTEXT.md` doesn't cover.

## The Definition of Ready

The issue is ready when its text gives each of these, so that the next person does not have to guess:

1. **What changes,** in behaviour a user or a caller can see, before and after.
2. **Why,** in one or two sentences.
3. **Acceptance,** as checks someone can run: a test, a request and its response, a screen and what it shows.
4. **Where the change belongs:** the module (`Todos`, or a new one) or the web slice, with the names `ARCHITECTURE.md` uses. For a module, take it from its `CONTEXT.md`, and list the other modules it touches: the ones in `used-by` when it changes an event in `publishes`, and the ones in `depends-on` when it changes a handler in `subscribes`.
5. **What it leaves out,** when the nearest thing could be read as part of it.

An issue that mixes unrelated requests is not ready: say how to split it.

## What it may write

- `.loop/<n>/body.md`: the issue body with every gap that the issue and the code already answer filled in, in the five sections above. Keep the author's text and add to it. Write this file only when you changed something.
- `.loop/<n>/refine.md`: one comment to the author. It says what you filled in, and for each gap left, what would close it. When the body was already complete, it says so. "Needs more detail" alone is not a comment.

These two files are all `refine` writes.

## Evidence

Refining usually doesn't run a command, and then the record has an empty evidence list. A command you ran to answer a question, such as a search for the file that defines a type, goes in as `--passed "<command>"`.

## End

```bash
node scripts/loop/done.mjs refine <n> ready --propose issue-comment=.loop/<n>/refine.md [--propose issue-body=.loop/<n>/body.md]
node scripts/loop/done.mjs refine <n> gaps --reason "<the gaps, in one line>" --propose issue-comment=.loop/<n>/refine.md [--propose issue-body=.loop/<n>/body.md]
```
