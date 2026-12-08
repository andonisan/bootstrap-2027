---
id: no-effects-in-the-web
title: "No effects in the web: useEffect is banned by the linter"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [web-lint, web-test]
scope: [apps/web/biome.json, apps/web/index.html, apps/web/src/shared/lib/theme.ts, apps/web/src/shared/ui/ThemeToggle.tsx]
modules: []
tags: [web]
---

# No effects in the web: useEffect is banned by the linter

## Context

`useEffect` has a few correct uses and many wrong ones: state copied from props, data fetched by hand, work that belongs in an event handler. The React docs spend a whole page, «You Might Not Need an Effect», on the wrong ones. Whoever writes the next component, a person or an agent, copies what the code around it does, so one misused effect becomes the pattern for the next.

Lauren Tan described the same problem in «All Code Is Slop (Except Mine)» (AI Engineer, from 5:26): anything that needs nuance to use well ends up misused, so her team bans `useEffect` in product code and allows it only inside the framework's own APIs. The problem stops coming up in review because it can't be written.

The web had one effect, in `ThemeToggle`. It was also a bug: it wrote `data-theme` on mount, so the page stopped following the system theme the moment it loaded, and a choice was lost on reload.

## Decision

- **Biome refuses effects.** `noRestrictedImports` in `apps/web/biome.json` fails on importing `useEffect`, `useLayoutEffect` or `useInsertionEffect` from `react`, and on the namespace or default import of `react`, which is the way around it (`React.useEffect`). Hooks are imported by name. The message lists what to use instead.
- **What to use instead.** Derive the value while rendering. Load server data with TanStack Query or a route loader. Do the work in the event handler that causes it. Read an outside source (the system theme, storage, the window) with `useSyncExternalStore` and a small store in `shared/lib`.
- **The theme is the first such store.** `src/shared/lib/theme.ts` keeps the theme: the system's until the person picks the other one. Only a pick that differs from the system is stored, and picking the system's theme again clears it. The page then follows the system again (Lea Verou, «Dark mode toggles should be a lot simpler»). An inline script in `index.html` applies the stored pick before the first paint, so the page doesn't flash the wrong theme. `ThemeToggle` reads the store with `useSyncExternalStore`.
- **An exception goes through this decision.** If something can only be done with an effect, it goes in a named hook in `shared/lib`, with an override for that one file in `apps/web/biome.json` and a line added here saying why. A `biome-ignore` comment would not pass: a comment needs an expiry day ([comments expire](2026-12-06-comments-expire.md)). Feature code still never imports an effect.

## Consequences

- The web has no effects today, and a new one fails `web-lint` before review.
- The theme now follows the system while nothing is picked, and remembers a pick across reloads. Storage that is blocked only means the pick lasts until reload.
- The web no longer imports the React namespace: hooks and types are imported by name.
- The inline script in `index.html` would need a hash or a nonce if the app ever sends a Content-Security-Policy with `script-src`. Today it sends none.
