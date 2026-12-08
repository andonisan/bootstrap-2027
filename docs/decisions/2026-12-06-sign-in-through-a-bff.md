---
id: sign-in-through-a-bff
title: "Sign-in through a BFF: Keycloak, sessions on the server, permissions in code"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [api-build, test-analyzers, test-functional, test-architecture, specs, test-chaos, e2e, web-lint, web-test]
scope: ["src/Bootstrap.Server/Auth/**", "src/Bootstrap.BuildingBlocks/Authorization/**", "src/Bootstrap.BuildingBlocks/RateLimiting/**", "src/Bootstrap.AppHost/Realms/**", src/Bootstrap.AppHost/AppHost.cs, src/Bootstrap.Server/Program.cs, "src/Modules/*/Bootstrap.Modules.*/Features/**", apps/web/src/shared/api/session.ts, apps/web/src/shared/lib/draft.ts, apps/web/src/app/router.tsx, apps/web/vite.config.ts, "apps/web/e2e/**", tests/Shared/TestSessions.cs]
modules: [Todos]
tags: [architecture, security, api, web]
---

# Sign-in through a BFF: Keycloak, sessions on the server, permissions in code

## Context

Until now anyone who reached the API could do anything. The next phase, flags managed from an admin screen (`docs/decisions/2026-12-06-feature-flags-in-code.md`), needs to know who is asking and what they may do. The web is a single-page app served by Vite on its own origin, and the API is `Bootstrap.Server`.

A single-page app can hold tokens itself, in memory or in storage, and send them as a bearer header. Then any script that runs in the page can read them, and a refresh token in browser storage is still there after the tab is closed. The IETF's draft on OAuth for browser-based apps recommends a backend for the frontend instead: the server is the OAuth client, keeps the tokens, and gives the browser only a session cookie.

## Decision

### Keycloak in the AppHost

- `AddKeycloak("keycloak")` with `WithRealmImport("./Realms")` starts Keycloak 26.8 (`quay.io/keycloak/keycloak:26.8`, `start-dev --import-realm`) and imports `src/Bootstrap.AppHost/Realms/bootstrap.json` on every start. The realm has the roles `member` and `admin`, the confidential client `bootstrap-bff` (standard flow only, PKCE S256, a mapper that writes the realm roles into a `roles` claim) and two test users, `admin` and `member`, whose passwords are their names. They exist only in this development realm.
- The client's secret is the AppHost parameter `bff-client-secret`, generated on the first start and kept in user secrets like the SQL passwords. The realm file reads it as `${BOOTSTRAP_BFF_CLIENT_SECRET}`, so no secret is in the repository.
- **The integration is a preview.** `Aspire.Hosting.Keycloak` and `Aspire.Keycloak.Authentication` exist only as `17.0.1-preview.1.26602.2` (MIT). They are pinned in `Directory.Packages.props`, and an upgrade is a commit that runs the chaos and end-to-end steps.
- Keycloak runs on http, with `WithoutHttpsCertificate()` (experimental, `ASPIRECERTIFICATES001`, suppressed on its line with the reason). The API and the web are on http in development too, and CI has no developer certificate. Outside development the issuer must be https: `BffOptions` refuses to start otherwise.
- `keycloak` has the chaos pause commands, like `postgres` and `mailpit`.

### The BFF in `Bootstrap.Server`, on the web's origin

The BFF is a few endpoints and two authentication schemes in the API host (`src/Bootstrap.Server/Auth/`). A separate service or a YARP gateway was the other option. The API already is the web's only backend. A separate BFF would add a process, a hop and a second place where the session is read, and nothing in this app needs them yet.

The Vite dev server proxies `/api`, `/auth` and `/signin-oidc` to the API with `changeOrigin: false`. The browser sees one origin, and the API builds Keycloak's `redirect_uri` from the browser's host. The cookie is the web origin's, and `SameSite=Strict` holds. This was checked by hand through the proxy: the sign-in, the callback, the cookie, `/auth/user`, a 403, a cross-site POST, the sign-out and its revocation.

### The session

- The cookie scheme is the default scheme, for authenticate, challenge and forbid. OpenID Connect (authorization code with PKCE, as a confidential client, with PAR when Keycloak offers it) runs only when `/auth/login` asks for it.
- The cookie is `__Host-bootstrap`: `HttpOnly`, `Secure`, `SameSite=Strict`, path `/`. It holds a random key, nothing else. The ticket, with the claims and the tokens Keycloak gave, stays on the server (`ServerSessions`, an `ITicketStore` on `IDistributedCache`, encrypted with Data Protection). Removing the entry revokes the session at once. The tokens stay on the server.
- The session lasts eight hours without a request (`Authentication:Oidc:SessionIdleTimeout`), sliding.
- `Bff` registers its own setup of the OIDC options after the Keycloak integration's. An `Authentication:Oidc:Authority` in configuration then replaces the issuer the integration finds through service discovery.
- The OIDC correlation and nonce cookies are `SameSite=Lax`. The callback is a top-level navigation back from Keycloak, and a strict cookie would not come with it. Both cookies live only until the callback.
- `/auth/login?returnUrl=` starts the sign-in and comes back to `returnUrl` if it is a path of this site, and to `/` otherwise. With Keycloak down it answers 503 `urn:bootstrap:identity-provider-unavailable` with `Retry-After: 30`.
- `POST /auth/logout` removes the session here, then ends the Keycloak session from the server with the refresh token, and redirects to `/`. A front-channel logout would put the id token in the browser's address bar. With Keycloak down, the session here is gone all the same.
- `GET /auth/user` answers the name and the permissions, or 401. It doesn't send a token or an id.
- Every `/api` endpoint answers 401 without a session and 403 without the permission. It never redirects: the cookie scheme's redirects are turned into those status codes.
- Every answer is `Cache-Control: no-store` unless it says otherwise.
- The in-memory distributed cache holds the sessions of one instance. A restart signs everyone out. More than one instance needs a shared `IDistributedCache` (Redis, PostgreSQL) and a shared Data Protection key ring. That is a change of registration, not of code.

### CSRF: Fetch Metadata, as ASP.NET Core 11 does it

ASP.NET Core 11 has `ICsrfProtection` (`DefaultCsrfProtection`), registered by default, which decides with Fetch Metadata (`Sec-Fetch-Site`) and falls back to the `Origin` header. Its middleware only marks endpoints that opt in to antiforgery, and does not reject a JSON request on its own (checked in a throwaway project). So `UseCrossSiteRequestCheck` calls `ICsrfProtection.ValidateAsync` for every request that changes state (anything but GET, HEAD, OPTIONS and TRACE) and answers 403 `urn:bootstrap:cross-site-request`. It runs before authentication. A client that is not a browser doesn't send those headers and passes, since it holds nobody's cookie. `SameSite=Strict` is the second line. The web sends the requests as before.

### Permissions in code

- A permission is a `Permission` (name `area.thing.action`, description, the roles that grant it), declared in the module that owns it and registered with `AddPermission`. `PermissionCatalog` refuses at startup a malformed name, a duplicate, a permission without a granting role and an unknown role. Keycloak carries roles only; the server translates them to permissions, so renaming or regranting one is a commit.
- `.RequirePermission(permission)` on an endpoint, in the style of `.RequireFlag()`, asks for the policy `permission:<name>`. `PermissionPolicies` (an `IAuthorizationPolicyProvider`) builds it on demand from a `PermissionRequirement`, and `PermissionHandler` checks it through the catalog.
- The fallback policy refuses every caller of an endpoint that declares neither a permission nor `AllowAnonymous`, with a 401 without a session and a 403 with one.
- Authorization is decided at the endpoint. The domain, the persistence and the handlers never see a `ClaimsPrincipal`. A handler that records who changed something, as an audit does, asks `ICaller` for the session's opaque user id (`sub`), never a name or a mail.

| Use case or endpoint | Permission | Roles |
| --- | --- | --- |
| `GetLists`, `GetList` | `todos.lists.read` | member, admin |
| `CreateList`, `AddItem`, `AssignItem`, `CompleteItem`, `ReopenItem`, `SetDueDate` | `todos.lists.write` | member, admin |
| `GET /api/admin/flags` (the flag catalog and its state, for the admin screen of the next phase) | `flags.manage` | admin |
| `GET /api/features`, `/auth/*`, the OpenAPI document, `/_chaos` (development only), `/health` and `/alive` (see below) | `AllowAnonymous` | anyone |

Lists are not per user yet: every member sees and changes every list, as before. Ownership is a domain rule for a later phase.

Reading and writing lists are two permissions, although both realm roles grant both today. A read-only role is then one line in `TodosPermissions`.

### Rate limits

- Every request but `/health` and `/alive` spends a token of its caller's bucket (token bucket: 100 at once, 20 back per second). The caller is the session's user id, or the client IP without a session.
- `/auth/login` and the administration endpoints (`RequireSensitiveRateLimit()`) also count against a sliding window: 10 a minute in 6 segments.
- A rejected request is a 429 problem `urn:bootstrap:rate-limited` with `Retry-After`.
- The limits are the `RateLimiting` section, validated at startup. The functional tests and the specifications raise the bucket so a test can fill a list of 200 items. The end-to-end host raises it because every Playwright worker is the same member. The end-to-end host and the Flags functional tests also raise the administration limit, since a flags test reads and saves the flags more than ten times a minute. `RateLimitTests` checks the real limit. One functional test spends a whole bucket, and each test is a user of its own, so no test spends another's.
- ASP.NET Core's `aspnetcore.rate_limiting.requests` counter is in the telemetry catalog, with its policy and result labels.

### Telemetry and hardening

- After authentication, the user's `sub` (opaque, never a name or a mail) goes on the request span as `user.id` and into the log scope of everything the request logs.
- The HTTP log writes the method, path, the allow-listed request headers, the status and the duration. `Cookie`, `Authorization` and `Set-Cookie` are off the allow-list, so they appear as `[Redacted]`.
- `/health` and `/alive` are anonymous in Development. Elsewhere they are mapped only when `HealthChecks:Port` is set, and answer only on that port, which the ingress does not publish.
- Calls to Keycloak go through the integration's `KeycloakBackchannel` client with its standard resilience: a 3 s attempt, 7 s in all, at most one retry and never on a POST, since an authorization code is redeemed once. A Keycloak that does not answer is logged and turned into a 503 or a finished sign-out, never a 500.

### The web

- The session enters the router's context in the root route's `beforeLoad` (`ensureQueryData(sessionQuery())`), and every route inherits it. The pages that need it are children of a pathless `signed-in` route whose `beforeLoad` sends the page to `/auth/login?returnUrl=<here>` without a session. A session that cannot be read (the API down) shows "The server could not be reached".
- A 401 from any query or mutation is decided in `shared/api` (`onUnauthorized`, wired into the query client's caches): the page goes to sign in and comes back. The forms keep what was typed in `sessionStorage` (`useDraft`) until the server takes it, so nothing typed is lost on the way. When storage is blocked, a draft lasts as long as the page.
- The header shows the user's name and a sign-out form that posts to `/auth/logout`. No token is in the browser, and there is still no effect in the web.
- Playwright has a `setup` project that signs in through Keycloak's form as the member and as the admin, and saves each session to `.verify/e2e-auth/`. The other tests start as the member.

## Rules

| Rule | What | Step |
| --- | --- | --- |
| A route mapped in a use case chains `RequirePermission` or `AllowAnonymous` | CQS012, with its cases in `UseCaseRulesTests` | `api-build`; `test-analyzers` |
| An endpoint declares a permission or `AllowAnonymous` | `EndpointAuthorizationTests.Every_endpoint_requires_a_registered_permission_or_says_it_allows_anonymous_callers` reads the endpoint data source; the fallback policy denies at runtime | `test-functional` |
| Every permission in the catalog is required by an endpoint | `EndpointAuthorizationTests` | `test-functional` |
| Authorization stays out of the domain and the persistence, and no module reads the user from the request | `LayerTests.Who_may_do_what_is_decided_at_the_endpoint_and_never_in_the_domain_or_the_persistence`, `LayerTests.No_module_reads_the_signed_in_user_from_the_request` | `test-architecture` |
| Without a session 401, without the permission 403, cross-site 403, past the limit 429 | `SessionTests`, `RateLimitTests` | `test-functional` |
| Who may do what, in plain language | `tests/Bootstrap.Specs/Features/Session.feature` | `specs` |
| No credential in the HTTP log; the user id in traces and logs | `RequestTelemetryTests` | `test-functional` |
| Keycloak down: sessions keep working, signing in is a 503 | `KeycloakTests` | `test-chaos` |
| The sign-in, the return, the cookie's flags, the sign-out and the roles in a real browser | `apps/web/e2e/session.spec.ts` | `e2e` |
| No effects in the web | Biome's `noRestrictedImports` | `web-lint` |
| No script of the web writes a cookie | Biome's `noDocumentCookie`, with its cases in `apps/web/lint/rules.test.ts` | `web-lint`; `web-test` |

## Consequences

- Every functional test, specification and chaos test runs with a session. The functional tests and the specifications sign in with a test header (`tests/Shared/TestSessions.cs`, `X-Test-User: <role> <id>`) that only their own server understands. The cookie scheme and the permissions are the real ones. The chaos tests sign in through Keycloak's form.
- Starting the app takes longer: the API waits for Keycloak, which imports the realm.
- The OpenAPI document has `/auth/*` and `/api/admin/flags`. The 401 and 403 of each endpoint are not described yet.
- The next phase adds the admin screen on `flags.manage`, and its writes go under `RequireSensitiveRateLimit()`.
