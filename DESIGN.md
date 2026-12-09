---
name: Bootstrap design system
description: Design tokens and intent for Bootstrap, a task list app. The tokens are defined in the app, without a design package.
source: "apps/web/src/app/styles/tokens.css (values) and index.css (Tailwind utilities)"
modes: [light, dark, system]
color:
  primitives:
    gray: { "0": "#ffffff", "50": "#f7f7f8", "100": "#ececee", "200": "#dcdce0", "400": "#8e8e96", "500": "#6c6c74", "600": "#55555c", "700": "#3d3d43", "800": "#26262b", "850": "#1c1c20", "900": "#151518", "950": "#0e0e10" }
    red: { "300": "#f2a39c", "600": "#b3261e" }
  semantic:
    background: { light: gray-50, dark: gray-950 }
    surface: { light: gray-0, dark: gray-900 }
    foreground: { light: gray-900, dark: gray-50 }
    muted-foreground: { light: gray-600, dark: gray-400 }
    border: { light: gray-200, dark: gray-800 }
    input: { light: gray-500, dark: gray-500 }
    primary: { light: gray-850, dark: gray-100 }
    primary-foreground: { light: gray-0, dark: gray-900 }
    danger: { light: red-600, dark: red-300 }
    ring: { light: gray-700, dark: gray-200 }
typography:
  family: { sans: "ui-sans-serif, system-ui, sans-serif" }
  scale: { small: "text-xs, 12px", body: "text-sm, 14px", title: "text-xl, 20px, semibold" }
radii: { control: md, card: lg }
spacing: { system: "Tailwind 4px scale", control-height: 36px, page-max-width: 768px }
---

# Bootstrap design system

## Overview

Bootstrap is a task list. The design is quiet and neutral: greys for everything, one red for what needs attention (an error, an overdue item). Nothing is decoration. A colour means something or it is grey.

The tokens are CSS custom properties in `apps/web/src/app/styles/tokens.css`. Each semantic token is one `light-dark()` pair of primitives, so light and dark cannot drift apart. Tailwind 4 reads them through `@theme inline` in `index.css`, and the components in `apps/web/src/shared/ui/` use only the semantic utilities (`bg-surface`, `text-muted-foreground`), never a primitive or a raw colour.

The theme follows the system. The toggle in the header sets `data-theme` on `<html>`, which pins `color-scheme`. Only a pick that differs from the system's theme is stored, in `localStorage`. `index.html` applies it before the first paint, and `apps/web/src/shared/lib/theme.ts` updates React when it changes. When storage is blocked, the pick lasts until the page reloads.

## Tokens

| Token | Use |
| --- | --- |
| `background` | The page |
| `surface` | Cards, inputs, list rows |
| `foreground` | Body text and titles |
| `muted-foreground` | Secondary text: counts, placeholders, dates, done items |
| `border` | Dividers and card edges (decorative, no contrast minimum) |
| `input` | The edge of a control, which has to be seen (3:1) |
| `primary`, `primary-foreground` | The one main action of a form |
| `danger` | Errors and overdue dates |
| `ring` | The focus outline |
| `scrim` | The veil behind a dialog, at half opacity (decorative, no contrast minimum) |

## Contrast

Measured with the WCAG 2 formula, rounded down to one decimal. `scripts/check-contrast.mjs` recomputes every row from `tokens.css` in `aspire do ci` and fails if a ratio is under its minimum or differs from the one written here. It also fails a colour written by hand under `apps/web/src`, outside `tokens.css`: a hex value, a colour function or a utility of the Tailwind palette. Text needs 4.5. A control edge or a focus ring needs 3.

| Text | On | Minimum | Light | Dark |
| --- | --- | --- | --- | --- |
| `foreground` | `background` | 4.5 | 17 | 18 |
| `foreground` | `surface` | 4.5 | 18.2 | 17 |
| `muted-foreground` | `background` | 4.5 | 6.9 | 5.9 |
| `muted-foreground` | `surface` | 4.5 | 7.3 | 5.6 |
| `primary-foreground` | `primary` | 4.5 | 16.9 | 15.4 |
| `danger` | `background` | 4.5 | 6.1 | 9.6 |
| `danger` | `surface` | 4.5 | 6.5 | 9.1 |
| `input` | `surface` | 3 | 5.2 | 3.5 |
| `ring` | `surface` | 3 | 10.7 | 13.3 |

## Components

`apps/web/src/shared/ui/` holds the whole set: `Button` (primary, ghost), `TextInput`, `Checkbox`, `Card`, `FieldError` and `ThemeToggle`. Buttons and text inputs are 36px high with an `md` radius, and cards take an `lg` radius with a `border` edge. Every interactive element shows a 2px `ring` outline on keyboard focus.

## Adding a colour

Add the primitive, add the semantic token as a `light-dark()` pair, map it in `@theme inline`, and add a row to the table above for every text or control that uses it. The check measures it from then on.
