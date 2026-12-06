---
id: decisions-as-code
title: "Decisions and practices are data a script checks"
decisions: [decisions-with-frontmatter, practices-explain-the-why]
rules: []
steps: [decisions, practices, loop-test]
---

# Decisions and practices are data a script checks

## Essence

Each decision has frontmatter: its status, the steps that enforce it and the paths it covers. Each practice sheet lists its decisions, rules and steps. Scripts check that what they cite exists, and answer which decisions and sheets apply to a path.

## The problem it solves here

To learn which decisions apply to a file, an agent had to read all of them. A decision said in prose which step enforced it, and nothing checked that the step existed. A rule that failed said what was wrong and not why. Now `node scripts/check-decisions.mjs --for <path>` lists the decisions for a path, and `node scripts/check-practices.mjs --find <text>` the sheets that explain a rule, a step or a path.

## Sketch

```yaml
id: results-and-a-domain-without-primitives
status: accepted
enforced-by: [api-build, test-analyzers, test-unit, test-functional, test-architecture, specs, sbom]
scope: ["src/Modules/**", "src/Bootstrap.BuildingBlocks/Results/**"]
```

The checks are [`check-decisions.mjs`](../../scripts/check-decisions.mjs) and [`check-practices.mjs`](../../scripts/check-practices.mjs).

## The cost

When a file moves, a scope glob that stops matching fails the build, and the scopes have to follow the code. Each accepted decision needs at least one practice sheet in the same change.

## The signal that it is missing

ADRs that nobody can map to code. Rules whose reason only one person remembers. Agents that change a file against a decision they never read.

## When not to apply it

For a decision that is history, such as starting from scratch, a scope and a step mean little. It says why in `unenforced-reason`.

## What enforces it

- `decisions` checks the frontmatter of each decision, its steps against `node scripts/verify.mjs --list`, its scopes against the files git tracks, and supersession both ways.
- `practices` checks the sheets: a sheet per accepted decision, its parts, and the decisions, rules and steps it cites.
- `loop-test` runs both scripts' tests against fixture repositories.

## Where it comes from

Michael Nygard, ["Documenting Architecture Decisions"](https://cognitect.com/blog/2011/11/15/documenting-architecture-decisions). Martin Fowler, ["Architecture Decision Record"](https://martinfowler.com/bliki/ArchitectureDecisionRecord.html).

## Decision

[Decisions have frontmatter, and a script checks it and lists the decisions for a path](../decisions/2026-12-05-decisions-with-frontmatter.md), and [a practice sheet per practice](../decisions/2026-12-06-practices-explain-the-why.md).
