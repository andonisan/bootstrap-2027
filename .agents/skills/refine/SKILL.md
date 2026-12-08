---
name: refine
description: |
  Take an issue to the Definition of Ready. The code stays as it is. Ends with ready, or with gaps that only the issue's author can close. Use for "refine issue 42" or the refine step of the issue loop.
---

# Refine

Take issue `<n>` to the Definition of Ready. Leave the code as it is: changing it is the job of `implement`. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/issue.json`: the issue body, labels and comments. If it is missing, run `node scripts/loop/context.mjs <n>` when you have a tracker credential. Inside the loop you have none, and a missing file ends the run as `blocked`.
- The domain and the area the issue touches, read in this order before the code. The order and the rules come from the `domain-modeling` convention of [mattpocock/skills](https://github.com/mattpocock/skills) (`setup-matt-pocock-skills/domain.md`).
  1. `GLOSSARY-MAP.md`: the contexts, one per module, and how they relate.
  2. The `GLOSSARY.md` of each context the issue touches, next to its module (`src/Modules/<Name>/GLOSSARY.md`).
  3. The files in `docs/decisions/` whose `modules` name the module or whose `scope` covers the paths (`node scripts/check-decisions.mjs --for <path>`). With each decision, its practice sheets in `docs/practices/` (`node scripts/check-practices.mjs --find <decision id>`): why the practice holds, what enforces it, and when it does not apply. When the issue goes against a practice, give the path of its sheet.
  4. The generated facts for that area: the module's endpoints, events, handlers, tables, relationships and decisions in `docs/model/model.json` (`node scripts/ask.mjs events <module>` prints them), and its contracts in `docs/contracts/`.
  5. Then the code the issue would touch, and `AGENTS.md` and `ARCHITECTURE.md` for a web slice or a kind of change that the model doesn't cover.

## The domain's words

- Write the body and the comment with the glossary's terms. Leave out a word the glossary lists under `_Avoid_`, and when the issue uses one, say which term it means.
- When a term the issue needs is in no glossary, note it in `refine.md` as a gap for `/domain-modeling`. Leave the glossary as it is: `refine` doesn't write it.
- When the change in the issue contradicts a decision, flag it in `refine.md` with the decision's id, and leave the decision to the author.

## The Definition of Ready

The issue is ready when its text gives each of these, so that the next person does not have to guess:

1. **What changes,** in behaviour a user or a caller can see, before and after.
2. **Why,** in one or two sentences.
3. **Acceptance,** as checks someone can run: a test, a request and its response, a screen and what it shows.
4. **Where the change belongs:** the module (one under `src/Modules/`, or a new one) or the web slice, with the names `ARCHITECTURE.md` uses. For a new or changed endpoint, the use case it is (`CompleteItem`), and whether it is a command or a query. For a module, list the other contexts it touches from the `## Relationships` of `GLOSSARY-MAP.md`: the ones that consume an event it changes, and the one that emits an event whose handling it changes.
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
