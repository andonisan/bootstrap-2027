---
id: the-web-is-a-client-of-the-api
title: "The web is a client of the API"
decisions: [vite-spa-instead-of-nextjs]
rules: []
steps: []
unenforced-reason: "It is a choice of framework. The web's steps would pass after a move off Vite, and nothing checks that the web has no server of its own."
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

No step enforces it. The web's steps (`web-build`, `web-test`, `e2e`) would pass on another framework. The BFF's same-origin cookie depends on the proxy, and the end-to-end tests go through it, which is the nearest thing to a check.

## Where it comes from

This repository's own experience with the earlier app. The Vite team, [server options](https://vite.dev/config/server-options) for the proxy. Dominik Dorfmeister, ["TanStack Router and Query"](https://tkdodo.eu/blog/tan-stack-router-and-query).

## Decision

[A Vite SPA instead of Next.js](../decisions/2026-12-05-vite-spa-instead-of-nextjs.md).
