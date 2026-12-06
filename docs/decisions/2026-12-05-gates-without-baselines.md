---
id: gates-without-baselines
title: "Quality gates without baselines"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [complexity, duplication, api-coverage, web-test]
scope: [scripts/check-complexity.mjs, ".jscpd.json", scripts/check-coverage.mjs, quality.config.json]
modules: []
tags: [quality]
---

# Quality gates without baselines

## Context

The earlier app's complexity and duplication gates carried baseline files: lists of the methods and files that already broke the rule, allowed to stay as long as they got no worse. Its comment check on diffs was a 300-line script with many rules. A new repository has no debt to baseline.

## Decision

- **Complexity:** `scripts/check-complexity.mjs` reads the merged Cobertura report and fails on any API method with a cyclomatic complexity above 10 (15 until [the move towards seven](2026-12-06-complexity-towards-seven.md)) or a CRAP score above 30. No baseline and no escape hatch. The web gets the same limit from Biome's `noExcessiveCognitiveComplexity` (15), and the API also with Sonar's S3776 (15).
- **Duplication:** jscpd 5 with `exitCode: 1` fails on any clone of 10 lines and 70 tokens in `src` or `apps/web/src`. No baseline and no wrapper script.
- **Comments:** at first, `scripts/check-comments.mjs` counted the comment lines a diff adds, at most 2 plus 10% of the code lines added. [Comments expire](2026-12-06-comments-expire.md) replaced that budget on 2026-12-06: no comment is allowed unless it starts with its expiry day.
- **Coverage:** floors per assembly and for the web in `quality.config.json`, set just under the measured value, and the check fails if a floor is lower than in the last commit.

## Consequences

- The first violation fails the build; it is fixed, not recorded.
- If debt ever has to be accepted, a baseline is a decision of its own, with its own record.
