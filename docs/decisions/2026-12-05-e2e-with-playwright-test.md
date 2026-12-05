# End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts

- **Status:** Accepted
- **Date:** 2026-12-05

## Context

The unit and functional tests stop at the API or at a fake `fetch`. Something has to drive the real web against the real API and database, the way a person uses it. There were two ways to do it with Aspire: Aspire.Hosting.Testing plus Microsoft.Playwright from a .NET test project, or Playwright Test in TypeScript pointed at the URL of an AppHost that `aspire start` runs.

## Decision

- Playwright Test 1.65.1 in TypeScript, in `apps/web/e2e/`, next to the code it drives, with the web's tooling: Biome lints it and `tsc` checks it. It reads the web URL from `E2E_BASE_URL`.
- The `e2e` step asks `aspire describe web` for the URL of the AppHost that is running. With none running, it starts one with `aspire start --isolated` (random ports, its own SQL Server container), waits for `api` and `web` with `aspire wait`, and stops that one by its process id at the end.
- Before the tests, `e2e/warm-up.ts` loads the page once: a Vite dev server that just started bundles its dependencies on the first load and then reloads the page.
- The tests follow the main flows: create a list, add an item, assign it and set its due date, complete it, and the validation error for an empty title. One more runs axe (`@axe-core/playwright` 4.14.1) on the lists page in light and dark, for WCAG 2.2 A and AA.
- Each test creates its own list with a unique name. The tests run in parallel, against a database that already has data.

## Consequences

- The .NET route would have run everything inside `dotnet test`, with the tests in a C# project away from the web. The TypeScript route needs the `aspire` CLI, which `mise install` provides, and a container runtime.
- A clean run starts SQL Server and the app, which takes most of the step's time. Locally, with `aspire start` already running, the step takes a few seconds and tests whatever that instance runs.
- The validation message comes from DataAnnotations ("The Title field is required."), and the web now shows the first field error of a 400 instead of its generic title.
