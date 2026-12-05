---
id: fsd-checked-by-steiger
title: "Feature-Sliced Design, checked by Steiger"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [web-fsd]
scope: ["apps/web/src/**", apps/web/steiger.config.ts]
modules: []
tags: [web, architecture]
---

# Feature-Sliced Design, checked by Steiger

## Context

Today the web has two pages, three features and one entity. A layering rule that is only written down drifts as soon as the app grows. Checking it from the start takes a few minutes of setup while the app is small.

## Decision

`apps/web/src` follows Feature-Sliced Design (`app`, `pages`, `features`, `entities`, `shared`), and Steiger with the FSD plugin's recommended rules checks it in the `web-fsd` step. One rule is off: `fsd/insignificant-slice`, which flags a slice used in only one place; with two pages, almost every slice is, and merging them back would hide the structure the app grows into. Tests may import a slice's internals.

## Consequences

- A slice is imported only through its `index.ts`, and a layer only from the layers below it; the build fails otherwise.
- Steiger's FSD plugin declares a peer dependency on TypeScript 5 while the app uses TypeScript 7; it works, and pnpm warns about it on install.
