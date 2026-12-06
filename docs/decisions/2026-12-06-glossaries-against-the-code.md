---
id: glossaries-against-the-code
title: "The glossaries against the code: a report now, blocking once its first findings are settled"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [glossary, loop-test]
scope: [scripts/check-glossary.mjs, "scripts/glossary/**", "src/Modules/*/GLOSSARY.md"]
modules: [Todos, Notifications, Flags]
tags: [domain, docs]
---

# The glossaries against the code: a report now, blocking once its first findings are settled

## Context

Each module has a `GLOSSARY.md` written by hand ([a glossary per context](2026-12-05-domain-glossaries.md)). The `model` step checks that it exists and that `GLOSSARY-MAP.md` is current, and nothing checked its words against the code: a term could be renamed in the code and stay in the glossary, and a new domain type could arrive without an entry.

## Decision

- `scripts/check-glossary.mjs` reads the terms of each glossary (`**Term**:`) and the C# of its module, Migrations left out. A term is found when the PascalCase words of the code, outside strings and line comments, contain its words in order, each cut to a stem (`Assignment` and `ItemAssigned` share `assign`). A top-level type of the module's `Domain/` folder is explained when its name contains the words of a term (`ItemId` contains `Item`). Its tests are in `scripts/glossary/`.
- The `glossary` step runs it in the commit stage, in `report` mode. On 2026-12-06 it reports 5 terms missing from the code and 14 domain types without a term:
  - Terms: `Who` in Flags, where the code says `ChangedBy`; `Assignment mail`, `Done mail`, `Due-soon mail` and `Overdue mail` in Notifications, where one `Notification` has a subject and a body, and no type or member says which kind of mail it is.
  - Types: `ChangedAt` and `ChangedBy` in Flags; `Body`, `DueMention`, `ItemMention`, `MessageId`, `SentAt` and `Subject` in Notifications; `CreatedAt`, `DueStatus`, `OccurredAt`, `TextRules`, `Title` and `TodosErrors` in Todos.
- **Why report first.** Each missing term is a question about the domain language, settled by renaming the code or the glossary, and the glossaries' owner answers it with `/grill-with-docs`, not a check. Several of the 14 types are value objects with plain words (`Title`, `Subject`, `SentAt`) that a glossary may leave out. A blocking step today would either fail every build or push entries written only to make it pass.
- `health-baseline.json` expects the step to be `blocking`, and the board shows the gap until it is. Once the five terms are settled, the step blocks on a term missing from the code. The types stay in the report until the glossaries' owner lists the kinds of value object that don't need an entry, and the script reads that list.

## Consequences

- A rename that leaves the glossary behind shows up in the step's output on the next run, and on the board as a mode gap.
- The stemming is crude: it cuts common English endings and nothing more. A term written with another word than the code uses (`Who` against `ChangedBy`) is reported, as it should be. Unrelated words with the same stem would hide each other.
