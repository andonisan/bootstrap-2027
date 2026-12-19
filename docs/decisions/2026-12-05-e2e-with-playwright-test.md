---
id: e2e-with-playwright-test
title: "End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [e2e, test-chaos, loop-test]
scope: ["apps/web/e2e/**", apps/web/playwright.config.ts, "tests/Bootstrap.EndToEnd.Host/**", src/Bootstrap.AppHost/BuiltOutput.cs, "scripts/release-output/**"]
modules: []
tags: [tests, web]
---

# End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts

## Context

The unit and functional tests stop at the API or at a fake `fetch`. Something has to drive the real web against the real API and database, the way a person uses it. There were two ways to do it with Aspire: Aspire.Hosting.Testing plus Microsoft.Playwright from a .NET test project, or Playwright Test in TypeScript pointed at the URL of a running AppHost.

## Decision

- Playwright Test 1.65.1 in TypeScript, in `apps/web/e2e/`, next to the code it drives, with the web's tooling: Biome lints it and `tsc` checks it. It reads the web URL from `E2E_BASE_URL`.
- The `e2e` step starts the AppHost through `tests/Bootstrap.EndToEnd.Host`, a console app on Aspire.Hosting.Testing 17.0.1. It waits until `keycloak`, `api` and `web` pass their health checks, prints the web URL, and stops the app when the step closes its input. The step passes that URL to Playwright.
- The host serves the web that `web-build` built, through `vite preview` (the `preview` script, with the same proxy as the dev server), and gives it a health check on `/`. On 2026-12-06 three CI runs failed an e2e test while the runner was saturated: `session.spec.ts` waited 5 seconds for Keycloak's `#username`, and `todos.spec.ts` 30 seconds for the `New list name` field. In both, the API's request log shows that the page never asked for `/auth/user`: Keycloak was already healthy, and the time went in the Vite dev server transforming about 190 modules on demand for every new browser context, next to StrykerJS, the chaos AppHost and the database tests. A built bundle is a few static files. The whole suite went from about 45 seconds to 8 on a laptop, and the tests run against the same bundle a release would serve. No timeout was raised.
- The API under test is the Release output `api-build` left. Aspire 17 builds every project of the AppHost before it starts it, as the resource `__dotnet-project-build`, and has no setting to skip that. `api-restore` restores with `--locked-mode`, so that build restored again and rewrote the Release output of `src/` while `model` was reading it, once for `e2e` and once for `test-chaos`, in parallel. On 2026-12-15 six runs of `aspire do ci` on a laptop gave five red ones, and the failing steps changed from run to run. The race of the unit tests (`docs/decisions/2026-12-06-ci-in-two-stages.md`) was behind part of them. Both hosts now call `UseBuiltOutput()` (`src/Bootstrap.AppHost/BuiltOutput.cs`), which replaces the arguments of that resource with `--version`, so it compiles nothing. `aspire start` still builds. `e2e` and `test-chaos` fail if a file of `bin/Release` or `obj/openapi` in `src/` changes while they run (`scripts/release-output/release-output.mjs`).
- Before the tests, `e2e/warm-up.ts` loads the page once and signs in, so that the first test does not pay for Keycloak's first login page.
- The tests follow the main flows: create a list, add an item, assign it and set its due date, complete it, and the validation error for an empty title. One more runs axe (`@axe-core/playwright` 4.14.1) on the lists page in light and dark, for WCAG 2.2 A and AA.
- A `setup` project signs in through Keycloak's own form as the development realm's member and admin, once each, and saves the sessions to `.verify/e2e-auth/` (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`). The other tests start as the member. `session.spec.ts` signs in and out from an empty browser and checks the cookie's flags. The host raises the API's rate limit, since every worker is that one member.
- The host gives PostgreSQL a session lifetime and no data volume. Each run starts from the seed data and never writes to the database of `aspire start`. Each test still creates its own list with a unique name, and the tests run in parallel.

## Consequences

- The .NET route would have run everything inside `dotnet test`, with the tests in a C# project away from the web. Here the tests are TypeScript and only the start-up is .NET.
- The first version started the app with `aspire start --isolated`. Inside `aspire do ci` that stopped the run itself: `aspire start` first stops every running instance of the same AppHost, and the AppHost that `aspire do` runs counts as one. Aspire.Hosting.Testing starts the app without the CLI.
- `scripts/verify.mjs` starts the AppHosts of the `e2e` and `test-chaos` steps without the `ASPIRE_BACKCHANNEL_PATH` and `ASPIRE_CLI_*` variables. With `aspire do`, each would inherit the CLI's backchannel socket path and try to bind it. When both start at once, one fails with "Address already in use".
- Aspire.Hosting.Testing 17.0.1 was two days old when it was added, under the week of `minimumReleaseAge`. It has to match the other Aspire packages, which are on 17.0.1.
- Starting the database and the app takes most of the step's time, about 40 seconds of the 60.
- The validation message comes from the use case's validator ("The item title is required."), and the web now shows the first field error of a 400 instead of its generic title.
