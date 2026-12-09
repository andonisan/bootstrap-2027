---
id: contrast-measured-in-the-build
title: "Contrast is measured in the build"
decisions: [design-tokens-with-light-dark]
rules: []
steps: [contrast]
---

# Contrast is measured in the build

## Essence

Each semantic colour token is one `light-dark()` pair. A script recomputes the contrast of each pair from the CSS and compares it with the table in `DESIGN.md`.

## The problem it solves here

The earlier app kept two blocks of tokens, one per theme, and wrote their contrast in its design document by hand. No step checked either of them. Here a token without its dark value does not parse, and a colour change that breaks a ratio fails the build until `DESIGN.md` says the new one.

## Sketch

```css
--foreground: light-dark(var(--gray-900), var(--gray-50));
```

The tokens are in [`tokens.css`](../../apps/web/src/app/styles/tokens.css), the table in [`DESIGN.md`](../../DESIGN.md), and the check in [`check-contrast.mjs`](../../scripts/check-contrast.mjs). The same step fails a colour written by hand in the web's source, such as `text-[#ff0000]` or `bg-amber-100`: a colour enters as a token.

## The cost

`light-dark()` needs a 2024 browser, and older ones fall back to no colour. A designer's change is two edits: the token and the table.

## The signal that it is missing

A dark theme with grey text on grey. A contrast table in a design file that nobody has opened since it was written.

## When not to apply it

A decorative colour behind no text and no control edge doesn't need a ratio, and the table leaves it out.

## What enforces it

`contrast` fails when a ratio is under its minimum (4.5 for text, 3 for control edges and the focus ring) or differs from the value written in `DESIGN.md`.

## Where it comes from

This repository's earlier bootstrap, whose hand-written table drifted. Adam Argyle, ["Page and component light-dark strategies"](https://nerdy.dev/page-and-component-light-dark-strategies).

## Decision

[Design tokens as light-dark() pairs, with measured contrast](../decisions/2026-12-05-design-tokens-with-light-dark.md).
