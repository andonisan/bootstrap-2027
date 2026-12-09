---
id: practices-explain-the-why
title: "A practice sheet per practice: the reason behind it, and what makes it hold"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [practices, loop-test, loop-lint]
scope: ["docs/practices/**", scripts/check-practices.mjs, "scripts/practices/**", "scripts/site/**", scripts/site.mjs, "src/Bootstrap.Analyzers/**", apps/web/biome.json, BannedSymbols.txt]
modules: []
tags: [docs, practices, agents, analyzers]
---

# A practice sheet per practice: the reason behind it, and what makes it hold

## Context

The decisions say what was chosen, when, and against what. A person or an agent new to the repository has a different question in front of a rule that fails: why is it like this? The answer was spread over a decision written for the people who made it, an analyzer's description and a reading list outside the repository. A decision can also give several practices: the one about `Result` gives errors as values, typed values in the domain, one door per aggregate, optimistic concurrency and the time from a provider. And someone who wants one of them in another project needs the reason, the check and the decision together.

## Decision

- **`docs/practices/<id>.md`, one sheet per practice.** Each has frontmatter (`id`, `title`, `decisions`, `rules`, `steps`, and `unenforced-reason` when no rule or step enforces it) and nine sections in a fixed order: essence, the problem it solves here with an example from this repository, a sketch that links the real file, the cost, the signal that it is missing, when not to apply it, what enforces it, where it comes from, and the decision. `docs/practices/README.md` explains the sections and how to take a practice to another repository: the sheet, its check and its decision together.
- **Where it comes from is a real source.** The author and the link come from the decision itself or from the reading lists the repository was built on. When a practice is this repository's own, the sheet says so.
- **The `practices` step runs `scripts/check-practices.mjs`.** It fails when an accepted decision has no sheet, when a sheet cites an unknown or superseded decision, an unknown rule or step, when a section is missing, empty or out of order, when a rule or step of the frontmatter is absent from "What enforces it", when "Decision" lacks the link to a decision of the frontmatter, when a relative link goes nowhere, and when a rule's message links a sheet that does not exist. A rule id is one the repository defines or configures: its analyzers, the diagnostics of `code-patterns.globalconfig`, `sonar.globalconfig` and `.editorconfig`, and Biome's rules. Its tests build a git repository per fixture in `scripts/practices/fixtures/`, run by `loop-test`.
- **The rules link their sheet.** Each analyzer of `src/Bootstrap.Analyzers` has a `helpLinkUri` to its sheet on GitHub, which IDEs show next to the diagnostic. The message of Biome's `noRestrictedImports` and the lines of `BannedSymbols.txt` name the sheet next to the decision.
- **`node scripts/check-practices.mjs --find <text>`** lists the sheets that cite a rule, a step or a decision, whose id or title has the text, or whose decisions have a path in their scope.
- **The question "why X?"** is answered by `node scripts/check-practices.mjs --find <rule, step, decision or path>`, which prints the sheets that explain it, and prints nothing when no sheet exists. A `why` skill that wrapped that command was removed on 2026-12-08: an agent given only the command did as well ([agent text proven by ablation](2026-12-08-agent-text-proven-by-ablation.md)).
- **The dashboard of the site lists the sheets** next to the decisions, with the rules and steps that enforce each one.

## Consequences

- A new accepted decision needs at least one sheet in the same change, or `practices` fails.
- A sheet whose `rules` and `steps` are both empty is allowed, with its reason, and it is a finding: a practice that is only written down. On adoption there was one, the Vite SPA, whose choice of framework no step can see.
- The sheets are prose, linted by `markdown` and `prose` like any document.
