---
id: tokens-stay-on-the-server
title: "The tokens stay on the server"
decisions: [sign-in-through-a-bff]
rules: [noDocumentCookie]
steps: [test-functional, test-chaos, e2e, web-lint, web-test]
---

# The tokens stay on the server

## Essence

The server is the OAuth client and keeps the tokens Keycloak gives it. The browser gets a cookie with a random key, which scripts in the page cannot read.

## The problem it solves here

A single-page app that holds tokens in memory or storage gives them to any script that runs in the page, and a refresh token in storage is still there after the tab is closed. Here the cookie `__Host-bootstrap` is `HttpOnly`, `Secure` and `SameSite=Strict`, and the ticket is stored in `ServerSessions`. Removing the entry revokes the session at once.

## Sketch

```text
browser --cookie--> /api (same origin through the Vite proxy) --session--> tokens on the server --> Keycloak
```

The BFF is in [`Bff.cs`](../../src/Bootstrap.Server/Auth/Bff.cs) and [`ServerSessions.cs`](../../src/Bootstrap.Server/Auth/ServerSessions.cs). State-changing requests pass the cross-site check in [`RequestGuards.cs`](../../src/Bootstrap.Server/Auth/RequestGuards.cs).

## The cost

Sessions live in memory of one instance, and a restart signs everyone out. More than one instance needs a shared cache and a shared Data Protection key ring. The API waits for Keycloak at startup.

## The signal that it is missing

An access token in `localStorage`. An `Authorization: Bearer` header built in browser code. A logout that only forgets the token on the client.

## When not to apply it

For a client that is not a browser, such as another service or a CLI, a bearer token is the normal path. The BFF is for the browser.

## What enforces it

- `SessionTests` in `test-functional`: 401 without a session, the cross-site 403, and no credential in the HTTP log.
- `KeycloakTests` in `test-chaos`: with Keycloak down, sessions keep working and signing in answers 503.
- `session.spec.ts` in `e2e`: the sign-in, the cookie's flags and the sign-out in a real browser.
- Biome's `noDocumentCookie` fails `web-lint` on a script in `apps/web/src` that writes a cookie, where a token would end up within reach of any script on the page. `lint/rules.test.ts` in `web-test` proves it.

## Where it comes from

The IETF's draft ["OAuth 2.0 for Browser-Based Applications"](https://datatracker.ietf.org/doc/draft-ietf-oauth-browser-based-apps/), cited by the decision. Sam Newman, ["Backends For Frontends"](https://samnewman.io/patterns/architectural/bff/). Tim Deschryver, ["Secure your YARP BFF with cookie-based authentication"](https://timdeschryver.dev/blog/secure-your-yarp-bff-with-cookie-based-authentication).

## Decision

[Sign-in through a BFF: Keycloak, sessions on the server, permissions in code](../decisions/2026-12-06-sign-in-through-a-bff.md).
