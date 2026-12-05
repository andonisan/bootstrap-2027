---
id: vite-spa-instead-of-nextjs
title: "A Vite SPA instead of Next.js"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: []
unenforced-reason: "A choice of framework. The web steps build and test whatever the web is, so none of them fails if it moves off Vite."
scope: [apps/web/vite.config.ts, apps/web/src/app/router.tsx, apps/web/package.json]
modules: []
tags: [web]
---

# A Vite SPA instead of Next.js

## Context

The web is a client of the API: every page needs a signed-in user and live data, nothing is public or needs indexing, and the API is the only server. The earlier app used Next.js as a static export, which gave none of Next.js's server features and kept its build, its routing conventions and its configuration.

## Decision

`apps/web` is a single-page app built with Vite, with TanStack Router for routing and TanStack Query for server state. Routes are declared in code (`src/app/router.tsx`), so there is no generated route tree to keep in sync. In development Vite proxies `/api` to the API, whose URL Aspire passes as `API_URL`. The browser only ever talks to one origin.

## Consequences

- No server rendering: the first paint waits for the JavaScript. For an app behind sign-in, that is acceptable.
- The build is `vite build` to static files that any web server, or the API itself, can serve.
- Routes are type-checked through TanStack Router's `Register` declaration, without a code generator.
