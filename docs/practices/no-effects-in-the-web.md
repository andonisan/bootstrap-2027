---
id: no-effects-in-the-web
title: "No effects in the web"
decisions: [no-effects-in-the-web]
rules: [noRestrictedImports]
steps: [web-lint, web-test]
---

# No effects in the web

## Essence

`useEffect` and its relatives cannot be imported in the web. A value is derived while rendering, server data comes from TanStack Query or a route loader, work happens in the event handler, and an outside source is read with `useSyncExternalStore`.

## The problem it solves here

The web had one effect, in `ThemeToggle`, and it was a bug: it wrote `data-theme` on mount, so the page stopped following the system theme the moment it loaded. Whoever writes the next component copies what the code around it does, and one misused effect becomes the pattern. Now the theme is a small store in `shared/lib`, read with `useSyncExternalStore`.

## Sketch

```ts
const theme = useSyncExternalStore(subscribeTheme, currentTheme);
```

The store is [`theme.ts`](../../apps/web/src/shared/lib/theme.ts), and the ban is in [`biome.json`](../../apps/web/biome.json).

## The cost

The few correct uses of an effect need a way through: a named hook in `shared/lib`, a `biome-ignore` that cites the decision, and a line added to the decision. Hooks are imported by name, never through the `React` namespace.

## The signal that it is missing

State copied from props. A `fetch` inside an effect with a flag for "loading". Effects that set state that another effect reads.

## When not to apply it

Inside a framework's own primitives, which need effects to sync with the outside world. The ban is for product code.

## What enforces it

- Biome's `noRestrictedImports` in `apps/web/biome.json` fails `web-lint` on importing `useEffect`, `useLayoutEffect` or `useInsertionEffect`, and on the namespace import of `react`. The message says what to use instead and links this sheet.
- `web-test` covers the theme store.

## Where it comes from

The React docs, ["You Might Not Need an Effect"](https://react.dev/learn/you-might-not-need-an-effect). Lauren Tan, ["All Code Is Slop (Except Mine)"](https://www.youtube.com/watch?v=O_zcc6Xl12g), from 5:26: her team bans `useEffect` in product code. Lea Verou, ["Dark mode toggles should be a lot simpler"](https://lea.verou.me/blog/2026/dark-mode-toggles/), for the theme.

## Decision

[No effects in the web: useEffect is banned by the linter](../decisions/2026-12-06-no-effects-in-the-web.md).
