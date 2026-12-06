---
id: end-to-end-in-a-real-browser
title: "End-to-end tests in a real browser against the real app"
decisions: [e2e-with-playwright-test]
rules: []
steps: [e2e]
---

# End-to-end tests in a real browser against the real app

## Essence

Playwright drives Chromium against the app Aspire starts: the web, the API, PostgreSQL, Keycloak and Mailpit. The tests follow the main flows a person goes through, and one runs axe for accessibility.

## The problem it solves here

The unit and functional tests stop at the API or at a fake `fetch`. Signing in through Keycloak's form, the cookie's flags, a mail that arrives after an assignment: only a real browser against the real app shows them. `session.spec.ts` signs in and out from an empty browser, and `notifications.spec.ts` waits for the mail in Mailpit.

## Sketch

The tests are in [`apps/web/e2e`](../../apps/web/e2e/), and [`tests/Bootstrap.EndToEnd.Host`](../../tests/Bootstrap.EndToEnd.Host/) starts the AppHost for them with Aspire.Hosting.Testing.

## The cost

About a minute per run, 40 seconds of it starting the app. Each test creates its own list with a unique name to run in parallel.

## The signal that it is missing

A release where each test passed and the sign-in page did not load. Accessibility checked by eye.

## When not to apply it

For a rule of the domain or a validation message, a unit or functional test is faster and points at the cause. The end-to-end tests cover the flows, not every case.

## What enforces it

`e2e` runs Playwright, and axe for WCAG 2.2 A and AA in light and dark, against the app that the host starts with Aspire.

## Where it comes from

The Playwright team, [authentication](https://playwright.dev/docs/auth), for the `setup` project that saves each session. Tim Deschryver, ["Revamped authentication with Playwright"](https://timdeschryver.dev/blog/revamped-authentication-with-playwright).

## Decision

[End-to-end tests with Playwright Test, in TypeScript](../decisions/2026-12-05-e2e-with-playwright-test.md).
