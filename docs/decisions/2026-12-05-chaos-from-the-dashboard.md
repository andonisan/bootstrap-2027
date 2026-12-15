---
id: chaos-from-the-dashboard
title: "Chaos from the dashboard: Aspire commands and an own fault switch"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [test-chaos, test-unit]
scope: [src/Bootstrap.AppHost/Chaos.cs, "src/Bootstrap.BuildingBlocks/Chaos/**", "tests/Bootstrap.ChaosTests/**", docs/chaos.md]
modules: []
tags: [chaos, resilience]
---

# Chaos from the dashboard: Aspire commands and an own fault switch

## Context

Milestone 4 asks for failures you can cause on purpose in development, from the Aspire dashboard, and for tests that cause the same failures in CI and check what the app does. The API itself has to break (slow, hung, failing), and so does the database (down, frozen). The API side needs a switch inside the server. The SQL side has to act on the container.

## Decision

- **The API's faults are an own middleware, `Bootstrap.BuildingBlocks.Chaos`, about 80 lines.** A `ChaosSwitch` singleton keeps one state: off, latency of N ms, or errors. `ChaosMiddleware` applies it to `/api` requests only, so `/health` and the switch itself keep working. `POST /_chaos/latency`, `/_chaos/errors` and `/_chaos/off` set it.
- **Polly's chaos strategies were the other option and were not taken.** Polly.Core 8 has `AddChaosLatency`, `AddChaosFault` and `AddChaosOutcome`, with injection rates and their own telemetry. They wrap the calls an app makes through a resilience pipeline, typically an `HttpClient`, and this API doesn't make outgoing HTTP calls: its faults have to hit incoming requests. Wrapping each request in a pipeline only to use the chaos strategies would add a package and a layer for a switch that is three states. The rates would also make the tests probabilistic. Here a fault applies to every request.
- **Off by default, and impossible outside Development.** `AddChaos` registers the switch only when the environment is Development and `Chaos:Enabled` is `true`. In Staging or Production nothing is registered, whatever the configuration says, and `/_chaos` is a 404. A unit test checks the five combinations.
- **The commands live in `src/Bootstrap.AppHost/Chaos.cs`** as two extension methods. `WithChaosFaultCommands()` on the API sets `Chaos__Enabled=true` and adds three HTTP commands (`WithHttpCommand`) that call the switch. The latency command takes the milliseconds as an argument. `WithChaosPauseCommands()` on any container adds "pause" and "resume", which run `pause` and `unpause` with the container runtime Aspire uses (`ASPIRE_CONTAINER_RUNTIME`, else docker) on the container's id. Stopping PostgreSQL uses the dashboard's built-in Stop and Start. Both methods do nothing the second time they are called.
- **The faults are visible in the telemetry.** Each injected fault logs a warning (event 9000) and tags the request span with `chaos.fault` and a `chaos.injected` event.
- **The cases are tested against the real AppHost.** `tests/Bootstrap.ChaosTests` starts it with Aspire.Hosting.Testing, without the web, with a 3 s request timeout and PostgreSQL in a volume of its own (so Stop and Start keep the database), and runs each case through the same commands the dashboard shows. It runs the Release output `api-build` left, as `e2e` does (`docs/decisions/2026-12-05-e2e-with-playwright-test.md`). `docs/chaos.md` lists the cases with their tests.

## Consequences

- `/_chaos` has no authentication. It exists only in Development, on the API that `aspire start` runs on the developer's machine.
- The chaos tests need a container runtime. Like the functional tests, the step prints SKIP without one, and with `CI` set the SKIP fails (`2026-12-05-skip-fails-in-ci.md`). They take about two minutes, most of it starting and restarting the database.
- The commands show in `aspire start` only because `AppHost.cs` calls the pause methods on `postgres`, `mailpit` and `keycloak` and the fault methods on `api`, and the test fixture leaves that wiring to it, which lets `The_dashboard_lists_the_chaos_commands_with_a_description` fail if the AppHost loses one.
- A container that is paused when the AppHost stops is still paused on the next start. The pause command's confirmation message says to resume it first.
