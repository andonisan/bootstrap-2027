---
id: layers-checked-in-the-web
title: "The web's layers are checked"
decisions: [fsd-checked-by-steiger]
rules: []
steps: [web-fsd]
---

# The web's layers are checked

## Essence

The web follows Feature-Sliced Design: `app`, `pages`, `features`, `entities` and `shared`. A slice is imported only through its `index.ts`, and a layer only from the layers below it. Steiger checks both.

## The problem it solves here

The web is small: a few pages and features, and one entity. A layering rule that is only written down drifts as soon as the app grows, and fixing it later means moving files that many imports point at. Checking it from the start took minutes while the app was small.

## Sketch

```text
app -> pages -> features -> entities -> shared      (an import goes down, never up or sideways)
import { useFlag } from '@/shared/api';             // through the slice's index.ts
```

The layers are the folders of [`apps/web/src`](../../apps/web/src/).

## The cost

A slice used in one place still needs its own folder and `index.ts`. `fsd/insignificant-slice` is off for that reason, while the app has few pages. Steiger's FSD plugin declares a peer dependency on TypeScript 5, and pnpm warns about it on install.

## The signal that it is missing

A `components` folder with everything in it. A feature that imports another feature's internals. Circular imports between pages.

## When not to apply it

For a web of one or two screens that will not grow, the layers cost more than they save.

## What enforces it

`web-fsd` runs Steiger with the FSD plugin's recommended rules.

## Where it comes from

The Feature-Sliced Design team, [the layers](https://feature-sliced.design/docs/reference/layers) and [the public API of a slice](https://feature-sliced.design/docs/reference/public-api).

## Decision

[Feature-Sliced Design, checked by Steiger](../decisions/2026-12-05-fsd-checked-by-steiger.md).
