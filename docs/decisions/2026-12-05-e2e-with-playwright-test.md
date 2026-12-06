---
id: e2e-with-playwright-test
title: "End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [e2e]
scope: ["apps/web/e2e/**", apps/web/playwright.config.ts, "tests/Bootstrap.EndToEnd.Host/**"]
modules: []
tags: [tests, web]
---

# End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts

## Context

The unit and functional tests stop at the API or at a fake `fetch`. Something has to drive the real web against the real API and database, the way a person uses it. There were two ways to do it with Aspire: Aspire.Hosting.Testing plus Microsoft.Playwright from a .NET test project, or Playwright Test in TypeScript pointed at the URL of a running AppHost.

## Decision

- Playwright Test 1.65.1 in TypeScript, in `apps/web/e2e/`, next to the code it drives, with the web's tooling: Biome lints it and `tsc` checks it. It reads the web URL from `E2E_BASE_URL`.
- The `e2e` step starts the AppHost through `tests/Bootstrap.EndToEnd.Host`, a console app on Aspire.Hosting.Testing 17.0.1. It waits until `api` and `web` pass their health checks, prints the web URL, and stops the app when the step closes its input. The step passes that URL to Playwright.
- Before the tests, `e2e/warm-up.ts` loads the page once: a Vite dev server that just started bundles its dependencies on the first load and then reloads the page.
- The tests follow the main flows: create a list, add an item, assign it and set its due date, complete it, and the validation error for an empty title. One more runs axe (`@axe-core/playwright` 4.14.1) on the lists page in light and dark, for WCAG 2.2 A and AA.
- A `setup` project signs in through Keycloak's own form as the development realm's member and admin, once each, and saves the sessions to `.verify/e2e-auth/` (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`). The other tests start as the member. `session.spec.ts` signs in and out from an empty browser and checks the cookie's flags. The host raises the API's rate limit, since every worker is that one member.
- The host gives PostgreSQL a session lifetime and no data volume. Each run starts from the seed data and never writes to the database of `aspire start`. Each test still creates its own list with a unique name, and the tests run in parallel.

## Consequences

- The .NET route would have run everything inside `dotnet test`, with the tests in a C# project away from the web. Here the tests are TypeScript and only the start-up is .NET.
- The first version started the app with `aspire start --isolated`. Inside `aspire do ci` that stopped the run itself: `aspire start` first stops every running instance of the same AppHost, and the AppHost that `aspire do` runs counts as one. Aspire.Hosting.Testing starts the app without the CLI.
- `scripts/verify.mjs` starts the AppHosts of the `e2e` and `test-chaos` steps without the `ASPIRE_BACKCHANNEL_PATH` and `ASPIRE_CLI_*` variables. With `aspire do`, each would inherit the CLI's backchannel socket path and try to bind it. When both start at once, one fails with "Address already in use".
- Aspire.Hosting.Testing 17.0.1 was two days old when it was added, under the week of `minimumReleaseAge`. It has to match the other Aspire packages, which are on 17.0.1.
- Starting the database and the app takes most of the step's time, about 40 seconds of the 60.
- The validation message comes from DataAnnotations ("The Title field is required."), and the web now shows the first field error of a 400 instead of its generic title.
