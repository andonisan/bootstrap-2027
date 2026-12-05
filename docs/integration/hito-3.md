# Integrating milestone 3: observability as code

What the `hito-3` branch leaves for the shared files. Everything else is already in the branch. The decisions are in [the telemetry catalog](../decisions/2026-12-05-telemetry-tested-against-a-catalog.md), [the Grafana stack](../decisions/2026-12-05-grafana-stack-opt-in.md) and [what was taken from Estimations](../decisions/2026-12-05-observability-ideas-from-estimations.md).

## Already in the branch

- `src/Modules/Todos/Bootstrap.Modules.Todos/Telemetry/TodosTelemetry.cs`: the module's `ActivitySource` and `Meter` (`Bootstrap.Modules.Todos`), registered as a singleton by `TodosModule.Add`. The endpoints emit a span per write (`todos.list.create`, `todos.item.add`, `todos.item.complete`, `todos.item.reopen`, `todos.item.assign`, `todos.item.schedule`) and record the metrics after the save.
- `src/Bootstrap.BuildingBlocks/Http/DomainRuleExceptionHandler.cs`: counts `bootstrap.domain_rules.broken` by `rule` (meter `Bootstrap.BuildingBlocks`) and logs `DomainRuleBroken`.
- `src/Bootstrap.ServiceDefaults/ServiceDefaultsExtensions.cs`: `AddSource("Bootstrap.*")` and `AddMeter("Bootstrap.*")` replace `AddSource(ApplicationName)`. A `Notifications` module whose source and meter are called `Bootstrap.Modules.Notifications` doesn't need a change here.
- `tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs`, `TelemetryCapture.cs`, and in-memory exporters in `ApiFixture.cs`. They run in the existing `test-functional` step.
- `src/Bootstrap.AppHost/Observability.cs`: `AddObservability(api)`, which does nothing unless `Observability:Grafana` is true.
- `observability/`: the catalog, the collector config, the Prometheus config, the rules and their tests, the Grafana provisioning and two dashboards.
- `scripts/check-observability.mjs`: the check, runnable alone (`node scripts/check-observability.mjs`; exit 0 pass, 1 fail, 3 skip).
- `Directory.Packages.props`: one added line, `OpenTelemetry.Exporter.InMemory` 1.21.0 (published 2026-11-11).
- `mise.toml`: one added line, `promtool = "3.16.0"` (released 2026-11-05).
- `package.json` and `pnpm-lock.yaml`: the root devDependency `yaml` 2.9.1 (published 2026-09-11), which the check uses to read the YAML files. On a lockfile conflict, take the other side's lockfile and run `pnpm add -Dw yaml@2.9.1` again.

## `src/Bootstrap.AppHost/AppHost.cs`

Add one line before `builder.AddCiPipeline();`:

```csharp
builder.AddObservability(api);
```

`api` is the variable that holds the `AddDotnetProject("api", …)` builder. `scripts/modules-diagram.mjs` ignores the call (it has no resource name in quotes), so `docs/modules.mmd` does not change and the opt-in containers are not in the diagram.

## `scripts/verify.mjs`

Add this function next to `slopwatch()` (`spawnSync` is already imported):

```js
// scripts/check-observability.mjs exits 3 when a tool could not run; the last line of its output says why.
async function observability() {
  const r = spawnSync('node', ['scripts/check-observability.mjs'], { cwd: ROOT, encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] });
  process.stdout.write(r.stdout ?? '');
  if (r.status === 3) return [SKIP, r.stdout.trim().split('\n').pop().replace(/^SKIP /, '')];
  return r.status === 0 ? PASS : FAIL;
}
```

And this entry in `STEPS`, after `modules-diagram`:

```js
  {
    id: 'observability', name: 'observability: catalog, dashboards, alert rules and their tests (promtool)', dependsOn: ['install'],
    run: observability,
  },
```

`install` is the dependency because the script imports `yaml`. `CiPipeline.cs` reads the list from `--list`, and stays as it is.

## `AGENTS.md`

In "Commands", after `aspire stop`:

```bash
Observability__Grafana=true aspire start   # also an OpenTelemetry Collector, Prometheus with the alerts, and Grafana with the dashboards
node scripts/check-observability.mjs       # the telemetry catalog, the dashboards, the alert rules and their tests
```

Rows for "Where things are":

```markdown
| The telemetry the API promises (metrics, labels, spans) | `observability/telemetry-catalog.json`, proved by `tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs` |
| Dashboards, alert rules and their tests, the collector and Prometheus config | `observability/`, checked by `scripts/check-observability.mjs` |
| The opt-in Grafana stack | `src/Bootstrap.AppHost/Observability.cs` |
| A module's spans and metrics | `src/Modules/<Module>/Bootstrap.Modules.<Module>/Telemetry/` |
```

## `ARCHITECTURE.md`

In "Projects", replace the `src/Bootstrap.AppHost` and `src/Bootstrap.ServiceDefaults` rows:

```markdown
| `src/Bootstrap.AppHost` | The Aspire AppHost: SQL Server, the API and the web for `aspire start`, the opt-in Grafana stack (`Observability.cs`), and the `aspire do ci` steps (`CiPipeline.cs`) |
| `src/Bootstrap.ServiceDefaults` | OpenTelemetry (listening to every `Bootstrap.*` source and meter), health checks, service discovery and resilience, shared by every service |
```

In "Layers inside a module", add a row:

```markdown
| `Telemetry/` | The module's `ActivitySource` and `Meter`, named after its assembly, and its log messages | The BCL and `Microsoft.Extensions.Logging` |
```

In "Adding a module", add a step after step 5:

```markdown
6. Call the module's `ActivitySource` and `Meter` `Bootstrap.Modules.<Name>`. The service defaults listen to every `Bootstrap.*` source and meter. Add each metric and span to `observability/telemetry-catalog.json`. The catalog test fails until the module emits them.
```

A new section before "The pipeline":

```markdown
## Observability

The API promises the telemetry in `observability/telemetry-catalog.json`: its metrics with their type, unit and labels, and its spans. `TelemetryTests` in the Todos functional tests reads what the OpenTelemetry pipeline exports, through in-memory exporters, and fails when a catalog entry is not emitted or a metric has a label the catalog does not declare. Counters start at zero, a metric is recorded after the save and only when the state changed, and labels take values from code, never from a request.

`aspire start` sends the telemetry to the Aspire dashboard. `Observability__Grafana=true aspire start` adds an OpenTelemetry Collector, which forwards everything to the Aspire dashboard and the metrics to Prometheus, and Grafana with the dashboards in `observability/grafana/dashboards/`. Prometheus evaluates the alerts in `observability/prometheus/rules/`. Each alert has two rule tests. In one, a bad series triggers it. In the other, a good series doesn't.
```

In "The pipeline" table, a row after `modules-diagram`:

```markdown
| `observability` | Dashboards, alert rules and rule tests query only what the telemetry catalog declares. Each alert has a test that triggers it and one that doesn't. promtool checks the config, the rules and the dashboard queries, and runs the rule tests. `otelcol-contrib validate` checks the collector config. CLI when installed (`mise install`), else its container |
```

## `README.md`

If the README lists the commands, add `Observability__Grafana=true aspire start` with "also Prometheus, Grafana and the alerts".

## `quality.config.json`

With this branch alone, the floors hold and the merged coverage is 99.53% for `Bootstrap.Modules.Todos` (floor 99%) and 94.59% for `Bootstrap.BuildingBlocks` (floor 93%). Raise the floors only from the numbers measured after merging every milestone.

## `docs/modules.mmd`

It stays as it is. See the AppHost note above.
