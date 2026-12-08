---
id: a-glossary-per-module
title: "A glossary per module"
decisions: [domain-glossaries, glossaries-against-the-code]
rules: []
steps: [model, glossary, markdown, prose]
---

# A glossary per module

## Essence

Each module has a `GLOSSARY.md` written by hand: its terms, what each one is, and the words to avoid for it. A map of the contexts is generated from the glossaries and the model.

## The problem it solves here

The model and the contracts record the facts of the code. No file held the language: what a List, an Item or an Assignment is, and which words the code used for the same thing. The first glossary found three such words, and a change of its own made the code say Item, Due date and Mail.

## Sketch

```markdown
**Item**:
One thing to do in a **List**, with a title. It can have an **Assignee** and a **Due date**.
_Avoid_: Todo, todo item
```

Each module keeps its glossary next to its projects, such as [`Todos/GLOSSARY.md`](../../src/Modules/Todos/GLOSSARY.md). [`GLOSSARY-MAP.md`](../../GLOSSARY-MAP.md) is generated.

## The cost

The glossaries are prose. The `glossary` step only reports where they and the code differ, so a drift does not fail the build. Renaming the code to the glossary's term is a change of its own.

## The signal that it is missing

The same concept under three names in the code, the issues and the UI. Reviews that argue about words.

## When not to apply it

For a module that is pure plumbing, with no language of the business, a glossary would be empty.

## What enforces it

- `model` fails when a module has no `GLOSSARY.md`, or when `GLOSSARY-MAP.md` differs from what the glossaries and the model give.
- `glossary` compares each glossary's terms with the module's code, and the module's domain types with the glossary. It reports and does not block yet.
- `markdown` and `prose` lint the glossaries.

## Where it comes from

Matt Pocock's [`domain-modeling` convention](https://github.com/mattpocock/skills), as the decision cites it. Eric Evans, the [DDD Reference](https://www.domainlanguage.com/wp-content/uploads/2016/05/DDD_Reference_2015-03.pdf): Ubiquitous Language.

## Decision

[Each module has a glossary written by hand, and GLOSSARY-MAP.md is generated from them and the model](../decisions/2026-12-05-domain-glossaries.md), and [the glossaries against the code](../decisions/2026-12-06-glossaries-against-the-code.md).
