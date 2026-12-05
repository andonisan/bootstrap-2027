# Integrating milestone 4: chaos

Milestone 4 did not touch the shared files. This page says what to change in each one, ready to paste. The cases and their tests are in `docs/chaos.md`. The decisions are in `docs/decisions/2026-12-05-chaos-from-the-dashboard.md` and `docs/decisions/2026-12-05-request-timeout-and-sql-limits.md`.

## Changes outside the shared files

- `src/Bootstrap.AppHost/Chaos.cs`: `WithChaosPauseCommands()` for any container and `WithChaosFaultCommands()` for the API. Both do nothing in publish mode and the second time they are called.
- `src/Bootstrap.BuildingBlocks/Chaos/`: the fault switch, its middleware and `/_chaos`, only in Development with `Chaos:Enabled`.
- `src/Bootstrap.BuildingBlocks/Http/RequestTimeoutExtensions.cs`: the 10 s request timeout and its 503 ProblemDetails.
- `src/Bootstrap.Server/Program.cs`: four lines, `builder.AddRequestTimeout()`, `builder.AddChaos()`, `app.UseRequestTimeout()` and `app.UseChaos()`. Milestone 2 changes the `modules` array in the same file, away from these lines.
- `src/Modules/Todos/Bootstrap.Modules.Todos/Persistence/TodosPersistence.cs`: a 5 s connect timeout.
- `apps/web/src/shared/api/http.ts`: a 15 s fetch timeout, with tests in `http.test.ts` and `App.test.tsx`.
- `tests/Bootstrap.ChaosTests/` (new, in `Bootstrap.slnx`) and unit tests in `tests/Bootstrap.UnitTests/BuildingBlocks/`.
- `Directory.Packages.props`: one added line, `Microsoft.AspNetCore.TestHost` 11.0.0 (released with .NET 11, the same day as `Microsoft.AspNetCore.Mvc.Testing` 11.0.0, which the repository already uses).

## `src/Bootstrap.AppHost/AppHost.cs`

Add `.WithChaosPauseCommands()` to the SQL Server builder and `.WithChaosFaultCommands()` to the API:

```csharp
var database = builder.AddSqlServer("sql")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume()
    .WithChaosPauseCommands()
    .AddDatabase("bootstrap");

var api = builder.AddDotnetProject("api", "../Bootstrap.Server/Bootstrap.Server.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithHttpHealthCheck("/health")
    .WithChaosFaultCommands();
```

`using Bootstrap.AppHost;` is already at the top. After this, the two calls in `tests/Bootstrap.ChaosTests/ChaosApp.cs` don't change anything. Delete them there, and the chaos tests also prove the wiring (the test `The_dashboard_lists_the_chaos_commands_with_a_description` then fails if the AppHost loses them). Then run `node scripts/modules-diagram.mjs` in case the diagram reads the new calls.

## `scripts/verify.mjs`

Add this entry to `STEPS`, after `test-functional`:

```js
  {
    id: 'test-chaos', name: 'api: chaos cases against the app Aspire starts (docs/chaos.md)', dependsOn: ['api-build'],
    run: () => containers
      ? verdict(dotnet('test', '--project', 'tests/Bootstrap.ChaosTests/Bootstrap.ChaosTests.csproj', '--no-build', '-c', 'Release'))
      : noContainers,
  },
```

`CiPipeline.cs` registers every step that `--list` prints, so it doesn't need a change. No other step picks the project up: its name ends in none of the suffixes `testProjects` looks for. It starts its own SQL Server, so it can run in parallel with `test-functional` and `e2e`. It takes about two minutes.

## `AGENTS.md`

In "Commands", after the `node scripts/verify.mjs --step <step>` line:

```bash
dotnet test --project tests/Bootstrap.ChaosTests   # the chaos cases of docs/chaos.md, against the AppHost (needs a container runtime)
```

In "Where things are", a row:

```markdown
| The chaos cases: what breaks, how to trigger it, what the user sees and the test | `docs/chaos.md`, the commands in `src/Bootstrap.AppHost/Chaos.cs`, the API's switch in `src/Bootstrap.BuildingBlocks/Chaos/`, the tests in `tests/Bootstrap.ChaosTests` |
```

## `ARCHITECTURE.md`

In the "Projects" table, change the BuildingBlocks row and add the chaos tests:

```markdown
| `src/Bootstrap.BuildingBlocks` | Shared by every module: `IModule`, `DomainRuleException`, the validation filter, the ProblemDetails handler for broken domain rules, the request timeout and the chaos switch |
| `tests/Bootstrap.ChaosTests` | The chaos cases of `docs/chaos.md`, against the AppHost started with Aspire.Hosting.Testing |
```

A section after "Modules":

```markdown
## Timeouts and chaos

Every request has a timeout (`Http:RequestTimeoutSeconds`, 10 s): past it the API answers 503 ProblemDetails `urn:bootstrap:timeout` with `Retry-After`, and an exception thrown after the timeout fired is reported as the timeout. A module's connection string gets a 5 s connect timeout, so a stopped SQL Server cannot hold a request for long. The web gives up after 15 s and shows its error state.

`aspire start` adds commands to the dashboard that break things on purpose: on `api`, latency, errors and off (the switch in `Bootstrap.BuildingBlocks.Chaos`, which exists only in Development); on `sql`, pause and resume, next to the built-in Stop and Start. `docs/chaos.md` lists each case, what the user sees, what the telemetry shows and the test in `tests/Bootstrap.ChaosTests` that proves it.
```

In "The pipeline" table, after `test-functional`:

```markdown
| `test-chaos` | The chaos cases of `docs/chaos.md` against the AppHost that Aspire.Hosting.Testing starts, with its own SQL Server |
```

## `README.md`, `docs/modules.mmd`, `quality.config.json`

These don't need a change. The new BuildingBlocks code is covered by the unit tests, under the existing `Bootstrap.BuildingBlocks` floor.

## Chaos cases for Notifications, once milestone 2 is merged

Each one goes into `docs/chaos.md` only with its test in `tests/Bootstrap.ChaosTests`. The fixture already removes the web. It must keep Mailpit.

1. **Mailpit down.** Add `.WithChaosPauseCommands()` to the Mailpit container in `AppHost.cs`. Stop and Start are built in. Case: stop (or pause) Mailpit, complete a Todos item, start it again. Expected: the request that completes the item answers 200 at once, because the outbox row is written in the same transaction; the dispatcher's send fails and the row is still pending, with its attempt count raised; after Start, the message arrives in Mailpit exactly once. Test: query Mailpit's HTTP API (`GET /api/v1/messages`) until the message is there, and assert one copy. For the paused variant the SMTP client needs its own timeout (if it uses MailKit, its default is two minutes), or the dispatcher hangs on the frozen Mailpit as SqlClient does on a frozen SQL Server.
2. **SQL Server stopped while the dispatcher runs.** Stop `sql` for longer than the dispatcher's interval, then Start it. Expected: the dispatcher logs the failure and keeps running. An unhandled exception in a `BackgroundService` stops the host by default since .NET 6, so this case proves it is caught. After Start, pending messages go out. Test: the API is still healthy after Start (the AppHost did not see it exit), and a message written before the stop arrives in Mailpit.
3. **A message that always fails.** If milestone 2 has a dead-letter or a maximum of attempts: a message whose handler throws every time ends as failed after N attempts and does not block the messages behind it. Test: one poison message and one good one, and the good one arrives.
4. **Connect timeout.** Give the Notifications `DbContext` the same 5 s connect timeout as `TodosPersistence`, or the stopped-SQL case takes 30 s and ends in a 500 for its endpoints.

Telemetry to check by hand for each: the dispatcher's log per failed attempt, with the exception, and the outbox span or metric that milestone 3 adds.
