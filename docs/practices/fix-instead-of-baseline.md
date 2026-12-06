---
id: fix-instead-of-baseline
title: "A gate is fixed, never baselined"
decisions: [gates-without-baselines, complexity-towards-seven]
rules: [S3776, noExcessiveCognitiveComplexity]
steps: [complexity, duplication, api-coverage, web-test]
---

# A gate is fixed, never baselined

## Essence

The quality gates have no list of known offenders. The first violation fails the build, and it is fixed, not recorded.

## The problem it solves here

The earlier app's complexity and duplication gates carried baseline files: the methods and files that already broke the rule, allowed to stay while they got no worse. The lists grew, and a new offender could hide next to an old one. A new repository has no debt to baseline, and this one started with none.

## Sketch

```text
complexity: CC <= 10 and CRAP <= 30 per API method      duplication: no clone of 10 lines and 70 tokens
coverage: floors per assembly, just under the measured value
```

The gates are [`check-complexity.mjs`](../../scripts/check-complexity.mjs), [`.jscpd.json`](../../.jscpd.json) and [`quality.config.json`](../../quality.config.json).

## The cost

A refactor can fail the build for a method it did not mean to touch. Debt that has to be accepted needs a decision of its own, with its record.

## The signal that it is missing

A baseline file that only grows. A gate with an escape hatch that everyone uses.

## When not to apply it

On a legacy codebase, a baseline is the way to start: fail on new offenders and shrink the list. That is a decision with its own record.

## What enforces it

- `complexity` reads the merged coverage report. Sonar's S3776 (15) holds the API, and Biome's `noExcessiveCognitiveComplexity` (15) the web.
- `duplication` runs jscpd over `src` and `apps/web/src`.
- `api-coverage` and `web-test` fail under their floors.

## Where it comes from

This repository's earlier bootstrap, whose baselines are what it left behind. Martin Fowler, ["Technical Debt Quadrant"](https://martinfowler.com/bliki/TechnicalDebtQuadrant.html), on debt taken on deliberately and recorded. Mark Seemann, *Code That Fits in Your Head* (2021), for seven as the limit of a method's cyclomatic complexity.

## Decision

[Quality gates without baselines](../decisions/2026-12-05-gates-without-baselines.md), and [complexity: the gate drops from 15 to 10, and the methods over 7 only go down](../decisions/2026-12-06-complexity-towards-seven.md).
