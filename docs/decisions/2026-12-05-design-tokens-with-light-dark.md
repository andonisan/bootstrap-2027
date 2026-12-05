---
id: design-tokens-with-light-dark
title: "Design tokens as light-dark() pairs, with measured contrast"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [contrast]
scope: [apps/web/src/app/styles/tokens.css, DESIGN.md, scripts/check-contrast.mjs]
modules: []
tags: [web, design]
---

# Design tokens as light-dark() pairs, with measured contrast

## Context

The earlier app kept two blocks of semantic tokens, one per theme, and wrote their contrast in its design document by hand, where nothing checked it.

## Decision

Each semantic token in `apps/web/src/app/styles/tokens.css` is one `light-dark()` pair of primitives, and `color-scheme` picks the theme: the system's by default, or the one the toggle pins with `data-theme`. The palette is neutral greys and one red. `DESIGN.md` keeps the token structure and a contrast table. `scripts/check-contrast.mjs` recomputes every ratio from `tokens.css` in the `contrast` step and fails if one is under its minimum (4.5 for text, 3 for control edges and the focus ring) or differs from the written value. Fonts are the system's.

## Consequences

- Light and dark cannot drift apart: a token without its dark value does not parse.
- `light-dark()` needs a 2024 browser. Older ones fall back to no colour.
- A colour change that breaks the table fails `aspire do ci` until `DESIGN.md` says the new ratio.
