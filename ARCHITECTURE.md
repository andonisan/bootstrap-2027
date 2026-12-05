# Architecture

Bootstrap is a modular monolith: one .NET host (`src/Bootstrap.Server`) that loads modules, a React SPA (`apps/web`), and SQL Server, all started by the Aspire AppHost (`src/Bootstrap.AppHost`).

## Projects

| Project | What it holds |
| --- | --- |
| `src/Bootstrap.AppHost` | The Aspire AppHost: SQL Server, the API and the web for `aspire start`, and the `aspire do ci` steps (`CiPipeline.cs`) |
| `src/Bootstrap.Analyzers` | The repository's own Roslyn analyzers, attached to every project by `Directory.Build.props` |
| `src/Bootstrap.ServiceDefaults` | OpenTelemetry, health checks, service discovery and resilience, shared by every service |
| `src/Bootstrap.BuildingBlocks` | What every module uses: `IModule`, `DomainRuleException`, the validation filter and the ProblemDetails handler for broken domain rules |
| `src/Bootstrap.Server` | The host: builds the app, lists the modules, migrates, seeds in Development, maps the endpoints |
| `src/Modules/Todos/Bootstrap.Modules.Todos` | The Todos module: lists and items |
| `tests/Bootstrap.UnitTests` | Domain tests, no I/O |
| `tests/Bootstrap.Analyzers.Tests` | The analyzers, run on small sources |
| `tests/Bootstrap.ArchitectureTests` | Module boundaries and layering, as tests |
| `tests/Bootstrap.Modules.Todos.FunctionalTests` | The module's HTTP API against a real SQL Server |

## Modules

A module is one project, `Bootstrap.Modules.<Name>`, whose only public type is its `<Name>Module` class (an `IModule`). Everything else is `internal`; the module's test projects see it through `InternalsVisibleTo`. A module owns its tables in a schema named after it (`todos`), its own `DbContext` and its own migrations.

Modules do not reference each other. When one needs to react to another (milestone 2), the publisher writes an integration event to its outbox and the other module consumes it; the event types go in a `Bootstrap.Modules.<Name>.Contracts` project, which is the only module project another module may reference.

### Layers inside a module

| Folder | Holds | May use |
| --- | --- | --- |
| `Domain/` | Entities and their rules: `TodoList.AddItem`, `TodoItem.Complete` | The BCL and `Bootstrap.BuildingBlocks.Domain` only |
| `Persistence/` | The `DbContext`, entity configurations, migrations and the development seed | `Domain/` and EF Core |
| `Endpoints/` | Minimal-API endpoints, request and response records | Everything above |

Endpoints validate the shape of a request (DataAnnotations, through `ValidationFilter<T>`; a failure is a 400 ValidationProblem), load the aggregate, call a domain method and save. A broken domain rule throws `DomainRuleException`, which `DomainRuleExceptionHandler` turns into a 422 ProblemDetails whose `type` names the rule. A missing list or item is a 404 ProblemDetails.

`tests/Bootstrap.ArchitectureTests` checks all of this: the modules the server hosts, no module referencing another module or a composition root, the module class as the only export, a schema per module, and the layering above (with ArchUnitNET).

### Adding a module

1. Create `src/Modules/<Name>/Bootstrap.Modules.<Name>/` with a `<Name>Module : IModule`, its `Domain/`, `Persistence/` (a `DbContext` with `public const string Schema = "<name>"`) and `Endpoints/`; copy the `InternalsVisibleTo` lines from the Todos project.
2. Add the first migration: `dotnet ef migrations add Initial<Name> -p <project> -s <project> -o Persistence/Migrations`.
3. Reference it from `Bootstrap.Server` and add it to the `modules` array in `Program.cs`.
4. Add it to `Bootstrap.slnx`, to the expected list in `ModuleBoundaryTests`, and give it a coverage floor in `quality.config.json` (the coverage step fails for a measured assembly without one).
5. Add `tests/Bootstrap.Modules.<Name>.FunctionalTests`; `verify.mjs` finds it by its suffix and gives it its own database.

## Analyzers

`src/Bootstrap.Analyzers` holds rules no package has. Each is a build error.

| Rule | What it forbids |
| --- | --- |
| `BOOT001` | A constructor (or primary constructor) that takes `IServiceProvider`. Composition-root files may: `.editorconfig` marks them with `bootstrap_composition_root = true` (the server's `Program.cs` and the module classes) |
| `BOOT002` | A `catch` whose body only returns a default (`null`, `default`, `false`, an empty collection, `Array.Empty`, `Enumerable.Empty`), or that calls a `Microsoft.Extensions.Logging` method without passing an exception |
| `BOOT003` | TODO for milestone 2, not implemented: only the module that owns an integration event may publish it |

A new rule goes in `Rules.cs`, its analyzer, `AnalyzerReleases.Unshipped.md` and a test in `tests/Bootstrap.Analyzers.Tests`.

## Web

`apps/web` is a Vite SPA in Feature-Sliced Design layers, checked by Steiger: `app` (router, providers, styles), `pages` (`lists`, `list`), `features` (`create-list`, `add-item`, `update-item`), `entities` (`todo`: types, queries, `ItemRow`) and `shared` (`api`, `ui`, `lib`, `testing`). A layer imports only from the layers below it, through each slice's `index.ts`. TanStack Query holds the server state; every mutation invalidates the `lists` queries. In development, Vite proxies `/api` to the API URL that Aspire passes in `API_URL`. `DESIGN.md` has the tokens and the components.

## The pipeline

`scripts/verify.mjs` defines every check as a step with an id and the steps it depends on. `CiPipeline.cs` asks it for the list (`--list`) and registers each step with `builder.Pipeline.AddStep` when the AppHost runs in publish mode, plus a `ci` step that depends on all of them. `aspire do ci` runs them in parallel along the dependencies; `aspire do <id>` runs one with what it needs; `node scripts/verify.mjs --step <id>` runs one step alone, and `node scripts/verify.mjs` runs them all in order with a summary.

| Step | What it checks |
| --- | --- |
| `install` | `pnpm install --frozen-lockfile` |
| `web-lint` | Biome: lint, format, cognitive complexity at most 15 |
| `web-typecheck` | `tsc --noEmit` |
| `web-fsd` | Steiger: FSD layers and public APIs |
| `web-test` | Vitest with coverage, then the web floor in `quality.config.json` |
| `web-build` | `vite build` |
| `contrast` | The contrast table in `DESIGN.md` against `tokens.css` |
| `api-restore` | `dotnet tool restore` and `dotnet restore` |
| `sonar-rules` | `sonar.globalconfig` is what `scripts/sonar-rules.mjs` writes, and no threshold in `SonarLint.xml` is higher than in the last commit |
| `api-build` | Release build, warnings as errors, code style enforced, curated analyzers |
| `test-unit` | Unit tests, with coverage |
| `test-architecture` | Architecture tests |
| `test-analyzers` | The BOOT analyzers' tests |
| `test-functional` | Every `*.FunctionalTests` project in parallel against one SQL Server container, one database each, with coverage |
| `api-coverage` | Merges the coverage and checks a floor per assembly |
| `complexity` | Every API method: cyclomatic complexity at most 15, CRAP at most 30 |
| `duplication` | jscpd: no clone of 10 lines and 70 tokens in `src` or `apps/web/src` |
| `comments` | The diff adds at most 2 comment lines plus 10% of its code lines, and every C# suppression has its reason on the same line |
| `markdown` | markdownlint, with one paragraph per line |
| `pr-template` | `.github/pull_request_template.md` keeps Summary, Evidence (with a "Not run" list) and Merge Danger (door and blast radius) |
| `semgrep`, `gitleaks`, `trivy` | Code, secrets, and dependencies and misconfiguration; the CLI when installed (`mise install`), else its container |

A step that cannot run here (no container runtime for the functional tests or a scanner) prints `SKIP` with the reason. When the functional tests skip, the coverage and complexity steps skip too, since their numbers would be wrong. NuGet vulnerabilities are checked by the build itself (`NuGetAudit`, with warnings as errors).

The thresholds only tighten: a coverage floor in `quality.config.json` lower than in the last commit fails `web-test` or `api-coverage`, and a Sonar threshold in `SonarLint.xml` higher than in the last commit fails `sonar-rules`.
