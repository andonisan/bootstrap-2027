# Chaos cases

Each case below breaks one thing on purpose, says what the app does about it, and names the test that proves it. A case without a test is not in this table.

## How to run them

- **From the dashboard.** `aspire start`, open the dashboard, and use the commands on a resource: `api` has "Chaos: slow down the API", "Chaos: make the API fail" and "Chaos: stop the API faults"; `sql` has "Chaos: pause sql" and "Chaos: resume sql", next to the built-in Stop and Start.
- **From code.** `app.ResourceCommands.ExecuteCommandAsync("<resource>", "<command>")` on an app started with Aspire.Hosting.Testing, as `tests/Bootstrap.ChaosTests` does. The API's switch is also plain HTTP: `POST /_chaos/latency` with `{"milliseconds": 2000}`, `POST /_chaos/errors` and `POST /_chaos/off`.
- **In CI.** `dotnet test --project tests/Bootstrap.ChaosTests` starts the AppHost without the web, with a 3 s request timeout and its own SQL Server, and runs every case in about two minutes. Without a container runtime the step prints SKIP; with `CI` set, a SKIP fails.

The fault injection exists only when the API runs in Development and `Chaos:Enabled` is `true`, which the AppHost's chaos commands set. In any other environment nothing is registered and `/_chaos` is a 404.

## The cases

The telemetry column is what the dashboard shows. Only the latency and the error log lines are asserted by a test. The rest was checked by hand in the logs of the test runs.

| Case | What breaks | Trigger | What the user sees | What the telemetry shows | Test |
| --- | --- | --- | --- | --- | --- |
| API latency | Every `/api` request waits before it runs; `/health` and `/_chaos` do not | `api` → "Chaos: slow down the API" (milliseconds); `chaos-api-latency` | The page shows "Loading…" for longer, then the data | A warning per request, event 9000: `Chaos fault injected: Latency (1500 ms) on /api/lists`; the request span is tagged `chaos.fault=Latency` and a `chaos.injected` event, and lasts longer | `ApiFaultTests.Latency_slows_every_api_request_but_not_the_health_check` (asserts the log line, not the span) |
| API hang | A request takes longer than the request timeout (10 s, `Http:RequestTimeoutSeconds`) | "Chaos: slow down the API" with more than the timeout, such as 60000 | A 503 ProblemDetails, type `urn:bootstrap:timeout`, `Retry-After: 5`, at the timeout. The web shows "The lists could not be loaded." instead of loading forever | `RequestTimeoutsMiddleware` warns "Timeout exception handled"; the span ends with 503 | `ApiFaultTests.A_hang_longer_than_the_request_timeout_is_a_503_problem_at_the_timeout`; `App.test.tsx` "says when the API is unavailable instead of loading forever" |
| API errors | Every `/api` request throws `ChaosException` | `api` → "Chaos: make the API fail"; `chaos-api-errors` | A 500 ProblemDetails with a `traceId` and no stack trace; `/health` stays 200; the web shows its error state | `ExceptionHandlerMiddleware` logs the exception at Error, with the trace id of the failed span | `ApiFaultTests.An_exception_is_a_500_problem_with_a_trace_id_and_no_stack_trace`, `ApiFaultTests.Turning_the_faults_off_restores_the_api` |
| SQL Server stopped | The `sql` container stops: connections are refused | `sql` → Stop, then Start (built-in); `resource-stop`, `resource-start` | A 503 ProblemDetails `urn:bootstrap:timeout` within the request timeout plus the connect timeout (15 s with the defaults). After Start, the API answers again without a restart | The `bootstrap-sql` health check logs Unhealthy and `api` turns unhealthy in the dashboard; the timeout warning logs the `SqlException` as its inner exception | `SqlServerTests.While_SQL_Server_is_stopped_the_api_answers_503_at_the_timeout_and_recovers_after_start` |
| SQL Server paused | The `sql` container freezes (`pause`): it keeps its connections open but never answers | `sql` → "Chaos: pause sql", then "Chaos: resume sql"; `chaos-pause`, `chaos-resume` | `/health` answers 503 within the timeout. A query on an already open connection waits until the resume, then answers 503 (see the known limit below). The web gives up each attempt after 15 s ("The server did not answer in time.") and shows its error state | The `bootstrap-sql` health check logs Unhealthy every few seconds; no request span ends until the resume | `SqlServerTests.While_SQL_Server_is_paused_health_fails_fast_but_a_query_waits_for_the_resume`; `http.test.ts` "gives up after the request timeout with an ApiError" |
| Chaos outside Development | `Chaos:Enabled=true` in Staging or Production | Configuration | Nothing: no middleware, `/_chaos` is a 404 | Nothing | `ChaosRegistrationTests.Chaos_exists_only_in_development_with_the_flag` |

## The known limit: a frozen SQL Server

Microsoft.Data.SqlClient 7.1.1 does not end a read on an open connection when the server stops answering without closing it. Neither the cancellation token nor the command timeout ends it. It waits for as long as the server is frozen (measured on macOS with Podman: more than 25 s with a 2 s token and a 3 s command timeout). The request timeout cancels the request, but the response can only go out when the read returns. Logging in on a new connection is bounded by the connect timeout, and the health check logs in on one of its own, outside the pool: it fails within the timeout.

The paused case fails if a query finishes while SQL Server is paused. A SqlClient that fixes the limit shows up as a failing test and a change to this page. Until then the web's 15 s fetch timeout is what keeps a person from waiting forever.

## What resilience the cases added

- A request timeout for every request (`Bootstrap.BuildingBlocks.Http.RequestTimeoutExtensions`): 503 ProblemDetails with `Retry-After`, and any exception thrown after the timeout fired is reported as the timeout.
- A 5 s connect timeout for every module's connection (`SqlServerConnectionString.ConnectTimeoutSeconds`): the pool's login is not cancellable, and the default 15 s made a request against a stopped SQL Server take 30 s and end in a 500.
- A pool that never blocks after a failed open (`PoolBlockingPeriod=NeverBlock`): with the outbox dispatcher polling a stopped SQL Server, the blocked pool failed requests at once with a 500 and kept failing after Start.
- One health check for the database, on a connection outside the pool (`SqlServerHealthCheck`): a check on a pooled connection waited for as long as SQL Server was paused.
- A 15 s timeout in the web's `http` client, and a network failure or that timeout as an `ApiError`. The pages show their error state for it.
