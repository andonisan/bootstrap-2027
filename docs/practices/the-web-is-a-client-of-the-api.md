---
id: the-web-is-a-client-of-the-api
title: "The web is a client of the API"
decisions: [vite-spa-instead-of-nextjs]
rules: [noRestrictedGlobals, noNodejsModules]
steps: [web-lint, web-test]
---

# The web is a client of the API

## Essence

The web is a single-page app built with Vite. The API is its only server, and the browser talks to one origin.

## The problem it solves here

Each page needs a signed-in user and live data, and nothing needs indexing. The earlier app used Next.js as a static export, which gave none of its server features and kept its build, its routing conventions and its configuration. Here routes are declared in code, with no generated route tree, and Vite proxies `/api` and `/auth` to the API in development.

## Sketch

```ts
// vite.config.ts: one origin for the browser
server: { proxy: { '/api': apiUrl, '/auth': apiUrl, '/signin-oidc': apiUrl } }
```

The routes are in [`router.tsx`](../../apps/web/src/app/router.tsx).

## The cost

No server rendering: the first paint waits for the JavaScript. Behind sign-in that is acceptable.

## The signal that it is missing

A second server in front of the API that only renders HTML from the API's data. The session read in more than one place.

## When not to apply it

Public pages that need indexing or a fast first paint without JavaScript need server rendering.

## What enforces it

- Biome's `noRestrictedGlobals` in `apps/web/biome.json` fails `web-lint` on `fetch`, `XMLHttpRequest`, `EventSource` or `WebSocket` anywhere in `src` but `src/shared/api/http.ts` and the tests. Every request goes through `http()`, which sends it to a path on the page's origin, with its deadline, and turns a failure into an `ApiError`. The message links this sheet.
- Biome's `noNodejsModules` fails `web-lint` on a Node module imported in `src`: the code in `src` runs in the browser, and a server of the web's own would need one. The configuration files and `e2e` run in Node and may.
- `lint/rules.test.ts` in `web-test` lints a request outside `http()`, a Node module in `src`, and the files that may do either, so a change to `biome.json` that loosens a rule fails.

The choice of Vite itself is not checked: `web-build` and `e2e` would pass on another framework. The BFF's same-origin cookie depends on the proxy, and the end-to-end tests go through it.

## Where it comes from

This repository's own experience with the earlier app. The Vite team, [server options](https://vite.dev/config/server-options) for the proxy. Dominik Dorfmeister, ["TanStack Router and Query"](https://tkdodo.eu/blog/tan-stack-router-and-query).

## Decision

[A Vite SPA instead of Next.js](../decisions/2026-12-05-vite-spa-instead-of-nextjs.md).
