---
name: propose
description: |
  Turn a ready issue into a short plan and the list of paths the change may touch. The code stays as it is. Use for "propose a plan for issue 42" or the propose step of the issue loop.
---

# Propose

Turn issue `<n>` into a plan that `implement` can follow and `review-diff` can check line by line. Leave the code as it is. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/issue.json`, and `.loop/<n>/body.md` when `refine` wrote one: that file is the ready version of the body.
- The domain and the area the issue touches, read in this order before the code. The order and the rules come from the `domain-modeling` convention of [mattpocock/skills](https://github.com/mattpocock/skills) (`setup-matt-pocock-skills/domain.md`).
  1. `GLOSSARY-MAP.md`: the contexts, one per module, and how they relate.
  2. The `GLOSSARY.md` of each context the issue touches, next to its module (`src/Modules/<Name>/GLOSSARY.md`).
  3. The files in `docs/decisions/` whose `modules` name the module or whose `scope` covers the paths (`node scripts/check-decisions.mjs --for <path>`). With each decision, its practice sheets in `docs/practices/` (`node scripts/check-practices.mjs --find <decision id>`): why the practice holds, what enforces it, and when it does not apply. When the issue goes against a practice, give the path of its sheet.
  4. The generated facts for that area: the module's endpoints, events, handlers, tables, relationships and decisions in `docs/model/model.json` (`node scripts/ask.mjs events <module>` prints them), and its contracts in `docs/contracts/`.
  5. Then the code the issue touches, enough to name the files, and `ARCHITECTURE.md` for the layers and how a module is added.
- The plan names domain concepts with the glossary's terms, never with a word it lists under `_Avoid_`. A term the plan needs and no glossary has goes under **Not in this change** as a gap for `/domain-modeling`.
- When the plan contradicts a decision, **Merge danger** names the decision's id and the reason to reopen it, and the plan leaves the decision file as it is.
- When `.loop/<n>/plan.md` already exists, this is a second pass: read the newer comments on the issue for the reason, and answer it in the new plan.

## What it may write

`.loop/<n>/plan.md`, with these five parts:

```markdown
## Plan

**What changes.** The behaviour before and after, in the issue's words.

**Where.** One line per file or folder that changes, with what changes in it. A new use case is one file, `Features/<Area>/UseCases/<UseCase>.cs`, made with the [`add-a-slice`](../add-a-slice/SKILL.md) skill, plus its span in `observability/telemetry-catalog.json`. Tests go next to the code they cover. A change to a published event lists the contexts that consume it, from the `## Relationships` of `GLOSSARY-MAP.md`.

**How it is checked.** The tests that will show it works, by project and name, and what each asserts. Leave out `aspire do ci`: verify runs it after implement.

**Merge danger.** One-way or two-way door, and what breaks if it is wrong: a migration that drops data and a published contract are one-way.

**Not in this change.** The nearest thing the issue does not ask for.
```

`.loop/<n>/seam.txt`: the paths the change may touch, one per line, each a path, a folder ending in `/`, or a glob (`*` within a folder, `**` across folders). It lists what **Where** names. A change to an endpoint, an event, a handler or a table also changes the generated files, so list `docs/`, and `GLOSSARY-MAP.md` when an event, a handler or the context map changes. Verify fails a change that touches a path missing from this list, or that changes an existing test missing from it. When the plan changes an existing test on purpose, list that test file and say why in **Where**.

Each line of the plan is work that `implement` does on this branch. A step that needs the change merged first belongs in the issue, outside the plan.

## Evidence

Proposing writes only inside `.loop/<n>/`. A command you ran to find where something is defined goes in as `--passed "<command>"`.

## End

```bash
node scripts/loop/done.mjs propose <n> next --propose issue-comment=.loop/<n>/plan.md
node scripts/loop/done.mjs propose <n> blocked --reason "<what stops a plan>"
```
