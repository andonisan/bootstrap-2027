# Practices

A decision in [`docs/decisions/`](../decisions/) records what was chosen, when, and against what. A practice sheet here says why the repository works that way, for someone who arrives new to it, a person or an agent, or who wants the same practice in another project. One decision can give several practices: [Result, value objects and one door per aggregate](../decisions/2026-12-06-results-and-a-domain-without-primitives.md) gives [errors as values](errors-as-values.md), [a domain without primitives](no-primitives-in-the-domain.md), [one door per aggregate](one-door-per-aggregate.md), [optimistic concurrency per aggregate](optimistic-concurrency-per-aggregate.md) and [the time from a provider](time-from-a-provider.md).

To ask "why is this like this?", run `node scripts/check-practices.mjs --find <rule, step, decision, word or path>`, or `/why <question>` with an agent ([the skill](../../.agents/skills/why/SKILL.md)).

## The parts of a sheet

A sheet is `docs/practices/<id>.md`, one idea, short enough to read in two minutes. It starts with frontmatter in the subset of YAML the decisions use:

```yaml
---
id: errors-as-values
title: "Errors as values"
decisions: [results-and-a-domain-without-primitives]
rules: [CQS008, CQS010, CQS011]
steps: [api-build, test-analyzers, test-functional, specs]
---
```

- `decisions`: the accepted decisions it comes from. A superseded one is refused, with the name of its successor.
- `rules`: the ids of the rules that fail when the practice is broken: the repository's analyzers (`src/Bootstrap.Analyzers/Rules.cs`), the diagnostics set in `code-patterns.globalconfig`, `sonar.globalconfig` or `.editorconfig` (`RS0030` reads `BannedSymbols.txt`), and Biome's rules in `apps/web/biome.json`.
- `steps`: the steps of `aspire do ci` that fail with it (`node scripts/verify.mjs --list`).
- `unenforced-reason`: only when `rules` and `steps` are both empty. A practice that is only written down is a finding, and this field says why nothing checks it yet.

Then the H1, the same as `title`, and nine sections, in this order:

| Section | Holds |
| --- | --- |
| Essence | The practice in one or two sentences |
| The problem it solves here | What went wrong, or would, in this repository, with an example from its code |
| Sketch | A few lines that show its form, and a link to the real file |
| The cost | What it costs, said plainly |
| The signal that it is missing | What a reader sees in a codebase that lacks it |
| When not to apply it | Where it does not pay |
| What enforces it | Every rule and step of the frontmatter, and the tests behind them |
| Where it comes from | Author and link of the source, from the decision or from the readings the repository was built on. No source is invented: when the practice is this repository's own, the section says so |
| Decision | A link to each decision of the frontmatter |

## What checks the sheets

The `practices` step runs `scripts/check-practices.mjs`. The step fails in these cases:

- An accepted decision has no sheet.
- A sheet cites an unknown decision, rule or step, or a superseded decision.
- A section is missing, empty or out of order.
- A rule or step of the frontmatter is absent from "What enforces it".
- "Decision" lacks the link to a decision of the frontmatter.
- A relative link goes nowhere.
- A rule's message in `src/Bootstrap.Analyzers/Rules.cs`, `apps/web/biome.json` or `BannedSymbols.txt` links a missing sheet.

Its tests are in `scripts/practices/`, and `loop-test` runs them. The reasons are in [the decision](../decisions/2026-12-06-practices-explain-the-why.md).

## Taking a practice to another repository

Copy three things together. One alone is a wish or a mystery.

1. **The sheet.** It tells the next person why. Rewrite "The problem it solves here" and "Sketch" with that repository's code. An example from another codebase convinces nobody.
2. **Its check,** the rule or the step named under "What enforces it". An analyzer is one file of `src/Bootstrap.Analyzers/` and its tests in `tests/Bootstrap.Analyzers.Tests/`. A Biome rule is a few lines of `biome.json`. A step is a script and its entry in `scripts/verify.mjs`. Bring the test of the check too, so the check itself is checked.
3. **Its decision,** written for that repository: what it chose, against what, and when. The sheet links it.

In another stack the check changes form and the sheet stays: an ArchUnit test, an ESLint rule or a Semgrep pattern can enforce the same practice. Say so in the sheet. Point the rule's message at the sheet there too. The person who reads a failing rule needs the reason most.
