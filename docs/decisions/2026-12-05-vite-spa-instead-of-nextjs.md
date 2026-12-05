# A Vite SPA instead of Next.js

- **Status:** Accepted
- **Date:** 2026-12-05

## Context

The web is a client of the API: every page needs a signed-in user and live data, nothing is public or needs indexing, and the API is the only server. The earlier app used Next.js as a static export, which gave none of Next.js's server features and kept its build, its routing conventions and its configuration.

## Decision

`apps/web` is a single-page app built with Vite, with TanStack Router for routing and TanStack Query for server state. Routes are declared in code (`src/app/router.tsx`), not generated from files, so there is no generated route tree to keep in sync. In development Vite proxies `/api` to the API, whose URL Aspire passes as `API_URL`; the browser only ever talks to one origin.

## Consequences

- No server rendering: the first paint waits for the JavaScript. For an app behind sign-in, that is acceptable.
- The build is `vite build` to static files that any web server, or the API itself, can serve.
- Routes are type-checked through TanStack Router's `Register` declaration, without a code generator.
