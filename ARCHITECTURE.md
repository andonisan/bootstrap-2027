# Architecture

Bootstrap is a modular monolith: one .NET host (`src/Bootstrap.Server`) that loads modules, a React SPA (`apps/web`), PostgreSQL and Mailpit, all started by the Aspire AppHost (`src/Bootstrap.AppHost`).

This page follows the arc42 template, sections 1 to 12. The views marked as generated come from one model of the code, `docs/model/model.json`, which `node scripts/model.mjs` extracts with Roslyn (see `docs/decisions/2026-12-05-one-model-from-the-code.md`). This page links them. A copy here would drift from them.

## 1. Introduction and goals

A working app to start a new repository from: a task list whose changes notify people through an outbox. Todos keeps lists and items, with due dates and assignees. Notifications mails an item's assignee when the item is assigned or done. The app grows in tagged milestones (`README.md`).

### Quality goals

| Priority | Goal | What it means here |
| --- | --- | --- |
| 1 | Changeable by a newcomer, person or agent | One command to run (`aspire start`) and one to check (`aspire do ci`). Module boundaries are tests, and the architecture views are generated from the code |
| 2 | Correct under failure | A change and its event are stored in one transaction. A stopped database or mail server delays a mail and keeps it. A request ends at its timeout (section 10) |
| 3 | Observable | The telemetry the API promises is a catalog, and a test fails when the code doesn't emit it |
| 4 | Checks that only tighten | Warnings are errors, no suppression baselines, and coverage floors, health floors and Sonar thresholds that can only move one way |

### Stakeholders

| Who | Expects |
| --- | --- |
| A developer or an agent new to the repository | To find where a change goes, run it, and know which checks and decisions apply (`node scripts/ask.mjs`, `node scripts/check-decisions.mjs --for <path>`) |
| The maintainers (`bootstrap-maintainers` in the event catalog) | A pipeline that says whether a change can merge, and decision records that say why things are the way they are |
| A person using the app | Lists that load or say why not, and one mail per assignment or completion |

## 2. Constraints

- .NET 11 and Aspire 17 for the backend and its orchestration. A React SPA built with Vite for the web (`docs/decisions/2026-12-05-vite-spa-instead-of-nextjs.md`).
- PostgreSQL for every module, one database and one schema per module, and a role per module (`docs/decisions/2026-12-06-postgresql-instead-of-sql-server.md`). Mailpit for mail in development (`docs/decisions/2026-12-05-mail-through-mailpit.md`).
- A container runtime (Docker or Podman) for `aspire start`, the functional tests and the chaos tests.
- Tools pinned in `mise.toml`, npm packages at least a week old (`minimumReleaseAge` in `pnpm-workspace.yaml`), NuGet versions in `Directory.Packages.props`.
- The repository starts from scratch, with the practices of an earlier bootstrap and none of its history (`docs/decisions/2026-12-05-start-from-scratch.md`).
- The code and its docs are in English. The code has no comments, except a temporary one that starts with its expiry day ([comments expire](docs/decisions/2026-12-06-comments-expire.md)). Prose passes Vale (`prose` step).

## 3. Context and scope

The bounded contexts and how they relate, generated: `docs/model/context-map.mmd`. Todos is upstream and publishes its events as a published language in `Bootstrap.Modules.Todos.Contracts`. Notifications is downstream behind an anti-corruption layer, declared in code with `[assembly: ContextRelationship("Todos", RelationshipPattern.AntiCorruptionLayer)]` and checked by `ContextMapTests` (`docs/decisions/2026-12-05-context-map-declared-in-code.md`).

The system context, its containers and the modules inside the API, generated as a LikeC4 model: `docs/architecture/model.c4` (`npx likec4 start docs/architecture` draws it). The person signs in through Keycloak and uses the web, the web calls the API, the API stores in PostgreSQL and sends mail through Mailpit.

| Neighbour | Interface |
| --- | --- |
| A person | The web (`apps/web`), which calls the API's `/api` endpoints with a session cookie |
| Keycloak | OpenID Connect, from the API as a confidential client: the person signs in on Keycloak's page, and the API keeps the session (section 8) |
| PostgreSQL | The `bootstrap` database, one schema per module (`todos`, `notifications`, `flags`) |
| Mailpit | SMTP, from Notifications' `SmtpMailSender` |
| The Aspire dashboard | OpenTelemetry from the API (section 8) |
| GitHub Actions | `.github/workflows/ci.yml` runs `aspire do commit-stage`, then `aspire do acceptance-stage`, on every pull request and push to `main` (section 8) |
| GitHub Pages | The public site at `https://andonisan.github.io/bootstrap-2027/`: the dashboard of the last build, the health board, the LikeC4 views and the event catalog, built on `main` by `scripts/site.mjs` (section 8) |

## 4. Solution strategy

- **A modular monolith.** The modules run in one process on one database and depend on each other only through integration events and their Contracts project (`docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md`).
- **A transactional outbox dispatched in process,** with an inbox per consuming module, and no broker until a consumer runs in another process (`docs/decisions/2026-12-05-outbox-in-process.md`).
- **Aspire as the one way to run and to check.** `aspire start` runs the app with its dependencies, and `aspire do ci` runs every check as a pipeline step.
- **Rules as checks.** Boundaries and layers are architecture tests, the repository's own conventions are Roslyn analyzers, telemetry is tested against a catalog, and each decision lists the step that enforces it (`docs/decisions/2026-12-05-decisions-with-frontmatter.md`).
- **One model of the code** for the views and for questions about it (section 6).

## 5. Building block view

### Projects

The projects of `Bootstrap.slnx`, each with the `<Description>` of its project file, generated (the `architecture-tables` step fails when the table is stale):

<!-- architecture-tables:projects:start (generated by scripts/architecture-tables.mjs) -->

| Project | What it holds |
| --- | --- |
| `src/Bootstrap.Analyzers` | The repository's own Roslyn analyzers, attached to every project by `Directory.Build.props` |
| `src/Bootstrap.AppHost` | The Aspire AppHost: PostgreSQL, Mailpit, Keycloak with the development realm of `Realms/`, the API and the web for `aspire start`, with a PostgreSQL role per module, and the `aspire do ci` steps (`CiPipeline.cs`) |
| `src/Bootstrap.BuildingBlocks` | Shared by every module: `IModule`, `Result<T>` and its closed `Error` (`Results/`), entities, aggregate roots with their domain events and value objects (`Domain/`), the outbox, the inbox and the dispatcher (`Messaging/`), the module connections and their PostgreSQL roles, the value-object conventions and the per-aggregate concurrency check (`Persistence/`), the validation filter, `ToHttp` and the traced ProblemDetails (`Http/`), the request timeout, the chaos switch (`Chaos/`), the permissions and their policies (`Authorization/`), the rate limits (`RateLimiting/`) and the `ContextRelationship` attribute (`Modules/`) |
| `src/Bootstrap.Server` | The host: builds the app, lists the modules, migrates, seeds in Development, maps the endpoints; and the BFF (`Auth/`): sign-in with Keycloak, the sessions on the server, the cross-site check and the request guards |
| `src/Bootstrap.ServiceDefaults` | OpenTelemetry (listening to every `Bootstrap.*` source and meter), health checks, service discovery and resilience, shared by every service |
| `src/Modules/Todos/Bootstrap.Modules.Todos` | The Todos module: lists and items, and its outbox |
| `src/Modules/Todos/Bootstrap.Modules.Todos.Contracts` | The integration events Todos publishes: `Assignment`, `Completion` |
| `src/Modules/Notifications/Bootstrap.Modules.Notifications` | The Notifications module: mails an item's assignee when it is assigned or done, with an inbox against redelivery |
| `src/Modules/Flags/Bootstrap.Modules.Flags` | The Flags module: the state of the ops and permission flags in PostgreSQL, behind the same gate, with its admin API (`/api/admin/flags`), a version per flag for `If-Match` and an audit of each change |
| `tools/Bootstrap.Model` | The model extractor: reads the solution with Roslyn through MSBuild and writes the code facts that `scripts/model.mjs` turns into `docs/model/model.json` |
| `tests/Bootstrap.Analyzers.Tests` | The analyzers, run on small sources |
| `tests/Bootstrap.EndToEnd.Host` | A console app that starts the AppHost with Aspire.Hosting.Testing for the Playwright tests in `apps/web/e2e/` |
| `tests/Bootstrap.ArchitectureTests` | Module boundaries, layering and the context map, as tests |
| `tests/Bootstrap.ChaosTests` | The chaos cases of `docs/chaos.md`, against the AppHost started with Aspire.Hosting.Testing |
| `tests/Bootstrap.Modules.Flags.FunctionalTests` | The flags' admin API against a real PostgreSQL: the permission, the 409 with the current flag, the audit, the kill switch over a stored state and the audience by role, user and share |
| `tests/Bootstrap.Modules.Notifications.FunctionalTests` | Todos changes through the API end in one mail in a real Mailpit, and a redelivered event in none |
| `tests/Bootstrap.Modules.Todos.FunctionalTests` | The module's HTTP API against a real PostgreSQL, the module roles, and a real trace compared with the model |
| `tests/Bootstrap.Specs` | The behaviour of lists, items and their mail as Gherkin scenarios (`Features/*.feature`), run by Reqnroll against the whole server, a real PostgreSQL and a real Mailpit |
| `tests/Bootstrap.UnitTests` | Domain tests, no I/O |

<!-- architecture-tables:projects:end -->

### Modules

The projects, their references and the AppHost's resources, generated from the code into `docs/modules.mmd` (the `modules-diagram` step fails when it is stale):

<!-- modules-diagram:start (generated by scripts/modules-diagram.mjs) -->

```mermaid
flowchart LR
  subgraph Host_and_shared["Host and shared"]
    Bootstrap_Analyzers["Bootstrap.Analyzers"]
    Bootstrap_AppHost["Bootstrap.AppHost"]
    Bootstrap_BuildingBlocks["Bootstrap.BuildingBlocks"]
    Bootstrap_Server["Bootstrap.Server"]
    Bootstrap_ServiceDefaults["Bootstrap.ServiceDefaults"]
  end
  subgraph Module_Flags["Module Flags"]
    Bootstrap_Modules_Flags["Bootstrap.Modules.Flags"]
  end
  subgraph Module_Notifications["Module Notifications"]
    Bootstrap_Modules_Notifications["Bootstrap.Modules.Notifications"]
  end
  subgraph Module_Todos["Module Todos"]
    Bootstrap_Modules_Todos_Contracts["Bootstrap.Modules.Todos.Contracts"]
    Bootstrap_Modules_Todos["Bootstrap.Modules.Todos"]
  end
  Bootstrap_Server --> Bootstrap_ServiceDefaults
  Bootstrap_Server --> Bootstrap_BuildingBlocks
  Bootstrap_Server --> Bootstrap_Modules_Todos
  Bootstrap_Server --> Bootstrap_Modules_Notifications
  Bootstrap_Server --> Bootstrap_Modules_Flags
  Bootstrap_Modules_Flags --> Bootstrap_BuildingBlocks
  Bootstrap_Modules_Notifications --> Bootstrap_BuildingBlocks
  Bootstrap_Modules_Notifications --> Bootstrap_Modules_Todos_Contracts
  Bootstrap_Modules_Todos_Contracts --> Bootstrap_BuildingBlocks
  Bootstrap_Modules_Todos --> Bootstrap_BuildingBlocks
  Bootstrap_Modules_Todos --> Bootstrap_Modules_Todos_Contracts
  subgraph AppHost_resources["AppHost resources"]
    res_postgres[("postgres")]
    res_bootstrap[("bootstrap")]
    res_todos_sql_password["todos-sql-password"]
    res_notifications_sql_password["notifications-sql-password"]
    res_flags_sql_password["flags-sql-password"]
    res_mailpit["mailpit"]
    res_bff_client_secret["bff-client-secret"]
    res_keycloak["keycloak"]
    res_api["api"]
    res_web["web"]
  end
  res_postgres --- res_bootstrap
  res_api -. WithReference .-> res_bootstrap
  res_api -. WaitFor .-> res_bootstrap
  res_api -. WithReference .-> res_mailpit
  res_api -. WaitFor .-> res_mailpit
  res_api -. WithReference .-> res_keycloak
  res_api -. WaitFor .-> res_keycloak
  res_web -. WaitFor .-> res_api
  res_web -. endpoint .-> res_api
  res_api -. runs .-> Bootstrap_Server
```

<!-- modules-diagram:end -->

A module is one project, `Bootstrap.Modules.<Name>`, whose only public type is its `<Name>Module` class (an `IModule`). Everything else is `internal`. The module's test projects see it through `InternalsVisibleTo`. A module keeps its tables in a schema named after it (`todos`), its own `DbContext` and its own migrations.

Modules do not reference each other. When one needs to react to another, the publisher writes an integration event to its outbox and the other module consumes it; the event types go in a `Bootstrap.Modules.<Name>.Contracts` project, which is the only module project another module may reference. A module that references another module's Contracts declares the relationship with `ContextRelationship` in its assembly, and with an anti-corruption layer it uses the upstream types only in its handlers and its module class.

`node scripts/ask.mjs events <module>` lists what a module raises, publishes and handles, each with its file and line.

### Layers inside a module

| Folder | Holds | May use |
| --- | --- | --- |
| `Domain/` | The aggregate and its rules (`TodoList.AddItem`, `TodoList.CompleteItem`), typed ids and value objects, the module's errors (`TodosErrors`) | The BCL and `Bootstrap.BuildingBlocks` (`Domain`, `Results`) only |
| `Persistence/` | The `DbContext`, entity configurations, migrations and the development seed | `Domain/` and EF Core |
| `Features/<Area>/UseCases/` | One file per use case (`CompleteItem.cs`): its route, request, command or query, validator and handler, nested in a class that is an `IUseCase` and has its `[UseCase]` name. What two use cases of an area share (`ItemView`) sits in `Features/<Area>/` | Everything above |
| `Telemetry/` | The module's `Meter`, named after its assembly, its log messages and the handlers of its domain events that count (`TodosProbe`) | The BCL, `Domain/` and `Microsoft.Extensions.Logging` |

A use case's endpoint injects its handler only, through `ICommandHandler<TCommand, TValue>` or `IQueryHandler<TQuery, TValue>`. The module registers the handlers and maps the routes of its assembly with `AddUseCases` and `MapUseCases`, which put two decorators in front of each handler: the telemetry one opens the use case's span and records `bootstrap.use_case.duration`, and the validation one runs the command's FluentValidation validator, whose rules call the value objects' factories. A failure is a 400 ValidationProblem, and the handler does not run. The handler loads the aggregate, calls a method of its root and saves. A business metric is counted by a handler of a domain event once the save went through. Why, and the CQS rules that check it, in [Use cases behind decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md). [The skill](.agents/skills/add-a-slice/SKILL.md) adds one. The domain returns a `Result<T>` for what can fail in an expected way, and the endpoint answers it through `ToHttp`. A broken rule becomes a 422 ProblemDetails with the rule in its `type`, a missing list or item a 404, and a save that lost to another request on the same list a 409. Members of entities and domain events use typed ids, value objects and enums, never primitives (DDD001), and an item changes only through its list (DDD002). Why, in [Result, value objects and one door per aggregate](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md).

`tests/Bootstrap.ArchitectureTests` checks all of this: the modules the server hosts, no module referencing another module (only its Contracts) or a composition root, the module class as the only export, a schema per module, the layering above (with ArchUnitNET), Notifications reaching Todos only through `Bootstrap.Modules.Todos.Contracts`, Todos knowing nothing of Notifications, Contracts containing only immutable integration events, the declared context map matching the references, and no module injecting another module's `DbContext`.

### Adding a module

1. Create `src/Modules/<Name>/Bootstrap.Modules.<Name>/` with a `<Name>Module : IModule`, its `Domain/`, `Persistence/` (a `DbContext` with `public const string Schema = "<name>"`) and `Features/<Area>/UseCases/`, registered with `AddUseCases` and mapped with `MapUseCases`. Copy the `InternalsVisibleTo` lines from the Todos project. To publish events, add a `Bootstrap.Modules.<Name>.Contracts` project, call `modelBuilder.AddOutbox()` and `services.AddOutbox<TContext>()`, and map the domain events in `SaveChanges`, as Todos does. To consume them, call `modelBuilder.AddInbox()`, register the handlers, call `services.AddMessageRetention<TContext>()` and declare the relationship with `[assembly: ContextRelationship(...)]`, as Notifications does. Read the connections with `ModuleConnection<TContext>.From`, migrate with `MigrateAsync` and add the database's check with `PostgresHealthCheck.AddTo`.
2. Add the first migration: `dotnet ef migrations add Initial<Name> -p <project> -s <project> -o Persistence/Migrations`.
3. Reference it from `Bootstrap.Server` and add it to the `modules` array in `Program.cs`.
4. Add it to `Bootstrap.slnx`, to the expected list in `ModuleBoundaryTests`, and give it a coverage floor in `quality.config.json` (the coverage step fails for a measured assembly without one, Contracts included).
5. Add `tests/Bootstrap.Modules.<Name>.FunctionalTests`. `verify.mjs` finds it by its suffix and gives it its own database.
6. Call the module's `ActivitySource` and `Meter` `Bootstrap.Modules.<Name>`. The service defaults listen to every `Bootstrap.*` source and meter. Add each metric and span to `observability/telemetry-catalog.json`. The catalog test fails until the module emits them.
7. Write the module's `GLOSSARY.md` next to its projects, in the format of the other glossaries, run `node scripts/model.mjs` and commit the regenerated model and views, `GLOSSARY-MAP.md` among them.

### The repository's own analyzers

`src/Bootstrap.Analyzers` holds rules no package has, each a build error, with their messages and descriptions in `Rules.cs`. The table below comes from that file and `AnalyzerReleases.Unshipped.md`: each rule, the practice sheet its message links and that sheet's decisions (the `architecture-tables` step fails when it is stale).

<!-- architecture-tables:analyzers:start (generated by scripts/architecture-tables.mjs) -->

| Rule | What it says | Category | Practice | Decisions |
| --- | --- | --- | --- | --- |
| `BOOT001` | Do not inject IServiceProvider | Design | [own-analyzers-for-own-conventions](docs/practices/own-analyzers-for-own-conventions.md) | [own-roslyn-analyzers](docs/decisions/2026-12-05-own-roslyn-analyzers.md) |
| `BOOT002` | Do not swallow an exception | Reliability | [own-analyzers-for-own-conventions](docs/practices/own-analyzers-for-own-conventions.md) | [own-roslyn-analyzers](docs/decisions/2026-12-05-own-roslyn-analyzers.md) |
| `BOOT003` | Only the module that declares an integration event publishes it | Design | [only-the-owner-creates-its-events](docs/practices/only-the-owner-creates-its-events.md) | [boot003-integration-event-ownership](docs/decisions/2026-12-05-boot003-integration-event-ownership.md) |
| `BOOT004` | A comment starts with the day it expires | Maintainability | [comments-expire](docs/practices/comments-expire.md) | [comments-expire](docs/decisions/2026-12-06-comments-expire.md) |
| `BOOT005` | A warning is suppressed with its justification, not with #pragma | Maintainability | [comments-expire](docs/practices/comments-expire.md) | [comments-expire](docs/decisions/2026-12-06-comments-expire.md) |
| `OPT001` | Options are validated when the app starts | Reliability | [fail-at-startup](docs/practices/fail-at-startup.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md), [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `DDD001` | The domain speaks in its own types | Design | [no-primitives-in-the-domain](docs/practices/no-primitives-in-the-domain.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) |
| `DDD002` | A child entity changes only through its aggregate root | Design | [one-door-per-aggregate](docs/practices/one-door-per-aggregate.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) |
| `CQS002` | A command or a query has one handler | Design | [one-file-per-use-case](docs/practices/one-file-per-use-case.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS003` | A request and its handler live inside their use case | Design | [one-file-per-use-case](docs/practices/one-file-per-use-case.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS004` | An endpoint injects its own handler and nothing else | Design | [cross-cutting-in-decorators](docs/practices/cross-cutting-in-decorators.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS005` | A module maps routes only inside a use case | Design | [one-file-per-use-case](docs/practices/one-file-per-use-case.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS006` | A query handler does not write | Design | [command-query-separation](docs/practices/command-query-separation.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS007` | A handler leaves spans and metrics to its decorator and its domain events | Design | [cross-cutting-in-decorators](docs/practices/cross-cutting-in-decorators.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS008` | A handler returns its failures | Design | [errors-as-values](docs/practices/errors-as-values.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) |
| `CQS009` | A command has a validator | Design | [one-source-per-rule](docs/practices/one-source-per-rule.md) | [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) |
| `CQS010` | A switch over a Result has an arm per case | Design | [errors-as-values](docs/practices/errors-as-values.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) |
| `CQS011` | An endpoint never returns a Result | Design | [errors-as-values](docs/practices/errors-as-values.md) | [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) |
| `CQS012` | An endpoint declares its permission or that it allows anonymous callers | Security | [permissions-denied-by-default](docs/practices/permissions-denied-by-default.md) | [sign-in-through-a-bff](docs/decisions/2026-12-06-sign-in-through-a-bff.md) |
| `CQS013` | An endpoint that creates takes an Idempotency-Key | Reliability | [idempotency-key](docs/practices/idempotency-key.md) | [idempotency-key-on-creating-posts](docs/decisions/2026-12-06-idempotency-key-on-creating-posts.md) |

<!-- architecture-tables:analyzers:end -->

A new rule goes in `Rules.cs`, its analyzer, `AnalyzerReleases.Unshipped.md` and a test in `tests/Bootstrap.Analyzers.Tests`.

### Web

`apps/web` is a Vite SPA in Feature-Sliced Design layers, checked by Steiger: `app` (router, providers, styles), `pages` (`lists`, `list`, `flags`), `features` (`create-list`, `add-item`, `update-item`), `entities` (`list`: types, queries, `ItemRow`) and `shared` (`api`, `ui`, `lib`, `testing`). A layer imports only from the layers below it, through each slice's `index.ts`. TanStack Query holds the server state. Every mutation invalidates the `lists` queries. In development, Vite proxies `/api`, `/auth` and `/signin-oidc` to the API URL that Aspire passes in `API_URL` with the browser's host. The web and the API share one origin and its session cookie. The root route reads the session (`/auth/user`) into the router's context, and the pages under the `signed-in` route send the page to sign in without one. A 401 does the same from any query or mutation, and the forms keep what was typed (`useDraft`). `DESIGN.md` has the tokens and the components.

## 6. Runtime view

### Events between modules

Every endpoint, domain event, integration event, handler and side effect, generated: `docs/model/events.mmd`. The event catalog, with each event's JSON Schema written by the outbox's own serializer options, generated: `docs/catalog/`. The contracts, generated: `docs/contracts/openapi.json`, the OpenAPI document ASP.NET Core writes on a Release build of the API, and `docs/contracts/asyncapi.json`, an AsyncAPI 3.0 document with a channel per integration event, a `send` operation for its module and a `receive` operation per handling module. The catalog shows both on the service pages and in its schema explorer ([why](docs/decisions/2026-12-05-contracts-from-the-code.md)). `node scripts/ask.mjs flow Completion` prints the same path as text, each step with its file and line. Each module has a `GLOSSARY.md` with the words of its domain, written by hand (`src/Modules/<Name>/GLOSSARY.md`), and `GLOSSARY-MAP.md` at the root, generated from the glossaries and the model, with each context and the events between them ([why](docs/decisions/2026-12-05-domain-glossaries.md)).

```mermaid
sequenceDiagram
  participant API as Todos endpoint
  participant DB as PostgreSQL
  participant D as OutboxDispatcher
  participant N as Notifications (NotifyAssignee)
  participant M as Mailpit
  API->>DB: SaveChanges: the item and its OutboxMessages row with the request's traceparent, one transaction
  loop every second
    D->>DB: the oldest due message no earlier one of its item holds back, with no span
    D->>N: publish in process, under a process span in the request's trace
    N->>DB: already in InboxMessages? then stop
    N->>M: SMTP
    N->>DB: Notifications and InboxMessages rows
    D->>DB: ProcessedAt, or Attempts, LastError and NextAttemptAt
  end
```

1. A domain method raises a domain event (`Item.Complete` raises `ItemCompleted`).
2. The module's `DbContext` maps it in `SaveChanges` (`TodosIntegrationEvents.From`) to an integration event from its Contracts project and adds it to the outbox table in its own schema (`todos.OutboxMessages`), in the same transaction as the change.
3. `OutboxDispatcher<TContext>`, registered with `services.AddOutbox<TContext>()`, publishes due messages in process to every handler registered with `AddIntegrationEventHandler<TEvent, THandler>()`. It claims one message at a time, the oldest due one that no earlier pending message with the same ordering key (an item's id) holds back, in a backoff included. The handlers get the events of one item in the order they occurred. A failure is retried with a doubling wait, and after the last attempt the message is marked failed. A payload that doesn't read as its event type is a poison message, marked failed on its first attempt. `Outbox` in the configuration sets the numbers. `MessageRetention<TContext>` deletes processed outbox and inbox rows after `MessageRetention:Retention` (7 days).
4. A handler checks and writes its module's inbox (`modelBuilder.AddInbox()`), so a redelivered message does nothing.
5. The trace follows the message. The outbox row keeps the `traceparent` and `tracestate` of the span that raised the event. A poll doesn't emit a span, so an idle outbox is silent. Each message it publishes gets a `process {EventType}` span (`Bootstrap.BuildingBlocks`, OpenTelemetry messaging conventions) whose parent is the stored context: the request, the dispatch, the handler's SQL and `notifications.mail.send` form one trace. `docs/decisions/2026-12-05-outbox-traces.md` says why it is a parent and not a link.

`docs/decisions/2026-12-05-outbox-in-process.md` says why there is no broker and when to add one.

`ModelTraceTests`, in the Todos functional tests, runs this path for an assigned item and compares the trace with the model: a table insert, an event or a mail the trace shows and the model lacks fails the test.

## 7. Deployment view

`aspire start` runs everything on one machine. The resources and what each uses, generated from `docs/model/model.json`:

<!-- architecture-tables:resources:start (generated by scripts/architecture-tables.mjs) -->

| Resource | Type | Parent or path | Uses | Declared at |
| --- | --- | --- | --- | --- |
| `api` | `DotnetProjectResource` | `src/Bootstrap.Server/Bootstrap.Server.csproj` | references `bootstrap`, `keycloak`, `mailpit`; waits for `bootstrap`, `keycloak`, `mailpit`; environment from `bff-client-secret` | [AppHost.cs:30](src/Bootstrap.AppHost/AppHost.cs#L30) |
| `bff-client-secret` | `ParameterResource` | - | - | [AppHost.cs:22](src/Bootstrap.AppHost/AppHost.cs#L22) |
| `bootstrap` | `PostgresDatabaseResource` | `postgres` | - | [AppHost.cs:10](src/Bootstrap.AppHost/AppHost.cs#L10) |
| `flags-sql-password` | `ParameterResource` | - | - | [AppHost.cs:16](src/Bootstrap.AppHost/AppHost.cs#L16) |
| `keycloak` | `KeycloakResource` | - | environment from `bff-client-secret` | [AppHost.cs:24](src/Bootstrap.AppHost/AppHost.cs#L24) |
| `mailpit` | `MailPitContainerResource` | - | - | [AppHost.cs:19](src/Bootstrap.AppHost/AppHost.cs#L19) |
| `notifications-sql-password` | `ParameterResource` | - | - | [AppHost.cs:14](src/Bootstrap.AppHost/AppHost.cs#L14) |
| `postgres` | `PostgresServerResource` | - | - | [AppHost.cs:5](src/Bootstrap.AppHost/AppHost.cs#L5) |
| `todos-sql-password` | `ParameterResource` | - | - | [AppHost.cs:12](src/Bootstrap.AppHost/AppHost.cs#L12) |
| `web` | `JavaScriptAppResource` | `apps/web` | waits for `api`; environment from `api` | [AppHost.cs:48](src/Bootstrap.AppHost/AppHost.cs#L48) |

<!-- architecture-tables:resources:end -->

`postgres` has a persistent lifetime, a data volume and the image tag fixed in `src/Bootstrap.AppHost/PostgresImage.cs`, the one the test containers use too, so no run pulls `latest`. `keycloak` runs on http and imports `src/Bootstrap.AppHost/Realms/` on every start: the roles, the `bootstrap-bff` client and two test users. The parameters are generated on the first start and kept in the AppHost's user secrets. `bff-client-secret` goes to both Keycloak and the API, and each `*-sql-password` to the connection string of its module's role. `api` has a health check on `/health`, and `web` is the Vite dev server with `API_URL` pointing at the API.

The API migrates each module's schema at start and seeds in Development. Each module can run on a PostgreSQL role of its own. `ConnectionStrings:bootstrap` is the deploy connection, which migrates and creates the module roles. `ConnectionStrings:bootstrap-<schema>`, when set, is the module's role, with `SELECT`, `INSERT`, `UPDATE` and `DELETE` on its schema and nothing else. `aspire start` sets both: `bootstrap-todos` connects as `bootstrap_todos`, `bootstrap-notifications` as `bootstrap_notifications` and `bootstrap-flags` as `bootstrap_flags`, each with its password parameter. The functional and chaos tests run the same way (`docs/decisions/2026-12-06-postgresql-instead-of-sql-server.md`).

There is no production deployment yet. The documentation site on GitHub Pages is the one thing published (section 8). Migrations at startup suit one instance (section 11). The outbox dispatchers of several replicas share the table under a row lock.

## 8. Crosscutting concepts

### Errors and validation

A field that its command's validator refuses gets a 400 ValidationProblem with the value object's message. When a domain rule breaks, the domain returns the error and the answer is a 422 ProblemDetails whose `type` names the rule (`urn:bootstrap:rule:list.full`). A missing list or item is a 404. When two requests change the same list at once, the second save fails on the list's version (`xmin`) and the answer is a 409 (`urn:bootstrap:conflict:list.changed`). An unhandled exception, a bug or a failure of the infrastructure, is thrown and becomes a 500 ProblemDetails with no stack trace. A ProblemDetails includes `traceId` (the trace the Aspire dashboard searches by) and `instance` (the path of the request).

### Timeouts and chaos

A request has a timeout, whatever its endpoint (`Http:RequestTimeoutSeconds`, 10 s): past it the API answers 503 ProblemDetails `urn:bootstrap:timeout` with `Retry-After`, and an exception thrown after the timeout fired is reported as the timeout. A module's connection string gets a 5 s connect timeout and a 10 s command timeout, so a stopped or frozen PostgreSQL cannot hold a request for long. The web gives up after 15 s and shows its error state.

`aspire start` adds commands to the dashboard that break things on purpose: on `api`, latency, errors and off (the switch in `Bootstrap.BuildingBlocks.Chaos`, which exists only in Development); on `postgres`, `mailpit` and `keycloak`, pause and resume, next to the built-in Stop and Start. `docs/chaos.md` lists each case, what the user sees, what the telemetry shows and the test in `tests/Bootstrap.ChaosTests` that proves it.

### Sign-in, permissions and rate limits

The API is the web's backend for the frontend (`docs/decisions/2026-12-06-sign-in-through-a-bff.md`). It signs the person in with Keycloak (authorization code with PKCE, as a confidential client) and keeps the session on the server. The browser holds only `__Host-bootstrap`, an `HttpOnly`, `Secure`, `SameSite=Strict` cookie with a random key, and never a token. Without a session an endpoint answers 401, and without the permission 403. The API never redirects. A request that changes state from another site is a 403, decided by ASP.NET Core 11's Fetch Metadata check. Every answer is `no-store`.

A module declares its permissions (`TodosPermissions`), and `.RequirePermission()` on an endpoint requires one of them. The server translates Keycloak's roles to permissions. The fallback policy refuses an endpoint that declares neither a permission nor `AllowAnonymous`. A caller has a token bucket, by user or by IP, and signing in and administration also have a sliding window: past either, a 429 with `Retry-After`. The user's opaque id is on the request span and in the log scope, and the HTTP log redacts `Cookie` and `Authorization`. Outside Development the health probes answer only on `HealthChecks:Port`.

### Observability

The API promises the telemetry in `observability/telemetry-catalog.json`: its metrics with their type, unit and labels, and its spans. `TelemetryTests` in the Todos functional tests reads what the OpenTelemetry pipeline exports, through in-memory exporters, and fails when a catalog entry is not emitted, a metric's type or unit differs from the catalog, a metric has a label the catalog does not declare, or an entry appears twice. Counters start at zero, a metric is recorded after the save and only when the state changed, and labels take values from code, never from a request. Background work traces what it does, not that it looked: the outbox's polls and the retention's reads run with instrumentation suppressed, and `TelemetryTests` checks that idle polls don't export a span and that completing an assigned item yields one trace from the request through `process Completion` to `notifications.mail.send`.

`aspire start` sends the telemetry to the Aspire dashboard, the one place to read traces, logs and metrics. The repository has no deployment, so it doesn't keep dashboards or alerts of its own ([why](docs/decisions/2026-12-05-aspire-dashboard-is-enough.md)).

### The pipeline

`scripts/verify.mjs` defines every check as a step with an id and the steps it depends on. `CiPipeline.cs` asks it for the list (`--list`) and registers each step with `builder.Pipeline.AddStep` when the AppHost runs in publish mode, plus a `commit-stage` and an `acceptance-stage` step that depend on the steps of their stage, and a `ci` step that depends on all of them. `aspire do ci` runs them in parallel along the dependencies; `aspire do <id>` runs one with what it needs; `node scripts/verify.mjs --step <id>` runs one step alone, and `node scripts/verify.mjs` runs them all in order with a summary. Each step appends its verdict and duration to `.verify/timings.jsonl`. Section 10 lists the steps.

### CI and project health

`.github/workflows/ci.yml` runs on every pull request and push to `main`, with `CI` set and the tools of `mise.toml`, in two jobs on Ubuntu: `commit` runs `aspire do commit-stage`, and `acceptance` runs `aspire do acceptance-stage` once it passed and uploads the reports, among them the SBOM and the scenarios' report (`docs/decisions/2026-12-06-ci-in-two-stages.md`).

On a push to `main` that passed, two more jobs publish the site at `https://andonisan.github.io/bootstrap-2027/`. `pages-build`, with read access only, runs `scripts/site.mjs` on the health artifact of the same run: the board at `/health/`, `likec4 build` of `docs/architecture` at `/architecture/`, an EventCatalog build of `docs/catalog` at `/catalog/` (its links to the decisions point at GitHub, and a broken link fails the build), and at the root a dashboard that renders the pipeline, the signals, the model, the contracts, the decisions, the specifications and the SBOM from the build's data and embeds the LikeC4 views and the catalog. `pages-deploy` holds the Pages permissions and only deploys. `node scripts/site.mjs` builds the same site in `_site/` after `aspire do ci` (`docs/decisions/2026-12-05-public-site-on-pages.md`).

The `health` step (`scripts/health.mjs`) reads the coverage, mutation and complexity reports and runs jscpd, Vale, aislop, slopwatch, the test inventory and the outdated-package commands. It compares each number with its floor in `health-baseline.json`. It fails when a number got worse, when a number has no floor, and when the baseline is looser than in `HEAD`. `--raise` moves the floors to what was measured when that is better. Signals that change without a commit here (outdated packages, durations, the DORA keys) are report-only, each with its reason in the baseline. It writes `docs/health/index.html`, a static board.

A practice declares its mode: `blocking` (a step that fails the build; every step of `verify.mjs` unless it says `mode: 'report'`), `threshold` (a signal with a floor) or `report`. `expectedModes` in `health-baseline.json` names the ones meant to be stricter, and the board lists each gap; an expectation, like a floor, never loosens. The site keeps `/health/history.json`, extended on each build from the one it published last, and draws each signal's trend as an SVG sparkline with its floor. The report-only `ai.*` signals count the commits on `main` with a `Co-Authored-By:` trailer naming an AI assistant, shown next to the blocking steps (`docs/decisions/2026-12-05-modes-trend-and-ai-share.md`).

There is no deployment. For the DORA keys, a merge or push to `main` stands for one: frequency, lead time from a change's first commit to `main`, change failure rate from reverts, `Fixes: <sha>` trailers and red CI on `main`, and time to restore as the time `main` remains red. They come from git, and from this workflow's runs when `gh api` answers (`docs/decisions/2026-12-05-health-and-dora-without-deployment.md`).

### The issue loop

`.conductor/workflows/issue-loop.yaml` takes one issue through the stages `refine`, `propose`, `implement`, `verify`, `review-diff` and `retro`. Each stage but verify is an agent that follows its skill in `.agents/skills/` and ends with a done record that `scripts/loop/done.mjs` checks against `.agents/schemas/done.v1.json`. After each agent, a script step (`scripts/loop/read-done.mjs`) validates the record and the flow routes on its outcome. Verify is a script, `scripts/loop/verify.mjs`: `aspire do ci` with `CI` set, then `scripts/check-change.mjs` against the base, with no credential in the environment. A rejected review goes back to `implement` twice at most.

`scripts/loop/run.mjs <issue>` runs it in three phases. `context.mjs` reads the issue with the person's `gh`. Conductor runs the agents without the tracker's credential, in the issue's worktree on `loop/<issue>`. `publish.mjs` prints what the done records propose and writes it only with `--apply`. Publishing refuses a branch that changes the loop, the CI pipeline or `quality.config.json` (the `PROTECTED` list of `publish.mjs`).

### Questions about the code

`GLOSSARY-MAP.md` and the glossaries answer the first question about a module without a command: what its words mean and which contexts it talks to. `node scripts/ask.mjs` answers from the model, each line with its file and line: `flow <event | route fragment>`, `who-handles <event>`, `events <module>` and `decisions <path>`. `node scripts/check-module-coupling.mjs` reports, for each module, the share of the commits on `main` that touch it and another module too.

## 9. Architecture decisions

Each decision is a file in `docs/decisions/` with frontmatter: its status, the steps that enforce it and the paths it applies to. `node scripts/check-decisions.mjs --for <path>` lists the decisions for a file, and the `decisions` step checks them all. The model links each module, event and handler to its decisions. The table is generated from the frontmatter:

<!-- architecture-tables:decisions:start (generated by scripts/architecture-tables.mjs) -->

| Decision | Title | Status | Enforced by |
| --- | --- | --- | --- |
| [anti-slop-layer](docs/decisions/2026-12-05-anti-slop-layer.md) | Anti-slop checks: one step per tool, pinned, CLI or container or npx | accepted | `slopwatch`, `aislop`, `prose`, `slopcheck`, `ai-guard`, `sonar-rules` |
| [architecture-in-arc42](docs/decisions/2026-12-05-architecture-in-arc42.md) | ARCHITECTURE.md moves to the arc42 sections and links the generated views | accepted | `markdown`, `prose`, `modules-diagram`, `architecture-tables` |
| [aspire-dashboard-is-enough](docs/decisions/2026-12-05-aspire-dashboard-is-enough.md) | No deployment, so the Aspire dashboard is enough | accepted | `test-unit`, `test-functional` |
| [boot003-integration-event-ownership](docs/decisions/2026-12-05-boot003-integration-event-ownership.md) | BOOT003: only the module that declares an integration event creates it | accepted | `test-analyzers`, `api-build` |
| [chaos-from-the-dashboard](docs/decisions/2026-12-05-chaos-from-the-dashboard.md) | Chaos from the dashboard: Aspire commands and an own fault switch | accepted | `test-chaos`, `test-unit` |
| [ci-on-github-actions](docs/decisions/2026-12-05-ci-on-github-actions.md) | CI on GitHub Actions: one job that runs aspire do ci | superseded by [ci-in-two-stages](docs/decisions/2026-12-06-ci-in-two-stages.md) | `loop-lint` |
| [context-file-per-module](docs/decisions/2026-12-05-context-file-per-module.md) | Each module has a CONTEXT.md generated from the model | superseded by [domain-glossaries](docs/decisions/2026-12-05-domain-glossaries.md) | `model`, `loop-test`, `markdown`, `prose` |
| [context-map-declared-in-code](docs/decisions/2026-12-05-context-map-declared-in-code.md) | The context map's patterns are declared in the downstream module and checked against its references | accepted | `test-architecture` |
| [contracts-from-the-code](docs/decisions/2026-12-05-contracts-from-the-code.md) | The OpenAPI and AsyncAPI contracts are generated from the code and checked | accepted | `model`, `api-build`, `loop-test` |
| [decisions-with-frontmatter](docs/decisions/2026-12-05-decisions-with-frontmatter.md) | Decisions have frontmatter, and a script checks it and lists the decisions for a path | accepted | `decisions` |
| [design-tokens-with-light-dark](docs/decisions/2026-12-05-design-tokens-with-light-dark.md) | Design tokens as light-dark() pairs, with measured contrast | accepted | `contrast` |
| [domain-glossaries](docs/decisions/2026-12-05-domain-glossaries.md) | Each module has a glossary written by hand, and GLOSSARY-MAP.md is generated from them and the model | accepted | `model`, `loop-test`, `markdown`, `prose` |
| [e2e-with-playwright-test](docs/decisions/2026-12-05-e2e-with-playwright-test.md) | End-to-end tests: Playwright Test in TypeScript, against the app Aspire starts | accepted | `e2e` |
| [executable-specifications-in-gherkin](docs/decisions/2026-12-05-executable-specifications-in-gherkin.md) | Executable specifications: Gherkin scenarios run by Reqnroll against the API | accepted | `specs`, `change-checks` |
| [fsd-checked-by-steiger](docs/decisions/2026-12-05-fsd-checked-by-steiger.md) | Feature-Sliced Design, checked by Steiger | accepted | `web-fsd` |
| [gates-without-baselines](docs/decisions/2026-12-05-gates-without-baselines.md) | Quality gates without baselines | accepted | `complexity`, `duplication`, `api-coverage`, `web-test` |
| [grafana-stack-opt-in](docs/decisions/2026-12-05-grafana-stack-opt-in.md) | Dashboards and alerts as code, in an opt-in Grafana stack | superseded by [aspire-dashboard-is-enough](docs/decisions/2026-12-05-aspire-dashboard-is-enough.md) | - |
| [health-and-dora-without-deployment](docs/decisions/2026-12-05-health-and-dora-without-deployment.md) | Project health as code, and DORA adapted to a repository without deployment | accepted | `health`, `loop-test` |
| [issue-loop-on-conductor](docs/decisions/2026-12-05-issue-loop-on-conductor.md) | The issue loop runs on Conductor, and agents only propose | accepted | `loop-lint`, `loop-test`, `change-checks`, `pr-template` |
| [mail-through-mailpit](docs/decisions/2026-12-05-mail-through-mailpit.md) | Mail through Mailpit, sent with System.Net.Mail | accepted | `test-functional`, `e2e` |
| [modes-trend-and-ai-share](docs/decisions/2026-12-05-modes-trend-and-ai-share.md) | Checks with a declared mode, a trend per signal, and the AI share beside the checks | accepted | `health`, `loop-test` |
| [module-boundaries](docs/decisions/2026-12-05-module-boundaries.md) | Module boundaries are measured in the history, checked in the types and enforced by SQL Server | superseded by [postgresql-instead-of-sql-server](docs/decisions/2026-12-06-postgresql-instead-of-sql-server.md) | `module-coupling`, `test-architecture`, `test-functional`, `test-chaos`, `e2e`, `test-unit`, `loop-test` |
| [module-diagram-from-code](docs/decisions/2026-12-05-module-diagram-from-code.md) | The module diagram is generated from the code | accepted | `modules-diagram` |
| [modules-and-validation](docs/decisions/2026-12-05-modules-and-validation.md) | Modules: an explicit list, internal by default, two kinds of error | superseded by [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) | `test-architecture`, `test-functional`, `test-unit` |
| [mutation-testing-in-ci](docs/decisions/2026-12-05-mutation-testing-in-ci.md) | Mutation testing runs in `ci`, as two steps | accepted | `mutation-api`, `mutation-web` |
| [notifications-under-chaos](docs/decisions/2026-12-05-notifications-under-chaos.md) | Notifications under chaos: a send timeout, poison messages and a retention for processed rows | accepted | `test-chaos`, `test-unit`, `mutation-api` |
| [observability-ideas-from-estimations](docs/decisions/2026-12-05-observability-ideas-from-estimations.md) | Observability ideas taken from Estimations | accepted | `test-functional` |
| [one-model-from-the-code](docs/decisions/2026-12-05-one-model-from-the-code.md) | One model is extracted from the code, and every architecture view is generated from it | accepted | `model`, `api-build`, `loop-test`, `test-functional` |
| [outbox-in-process](docs/decisions/2026-12-05-outbox-in-process.md) | Modules talk through a transactional outbox, dispatched in process | accepted | `test-unit`, `test-functional`, `test-architecture`, `test-analyzers`, `mutation-api` |
| [outbox-traces](docs/decisions/2026-12-05-outbox-traces.md) | The outbox traces real work only, and continues the trace that raised the event | accepted | `test-unit`, `test-functional`, `mutation-api` |
| [own-roslyn-analyzers](docs/decisions/2026-12-05-own-roslyn-analyzers.md) | The repository's own Roslyn analyzers: BOOT001 and BOOT002 | accepted | `test-analyzers`, `api-build` |
| [public-ready](docs/decisions/2026-12-05-public-ready.md) | The repository is checked as ready to be public, under the MIT license | accepted | `public-ready`, `loop-test` |
| [public-site-on-pages](docs/decisions/2026-12-05-public-site-on-pages.md) | A public site on GitHub Pages: the health board, the architecture views and the event catalog | accepted | `loop-lint`, `loop-test` |
| [request-timeout-and-sql-limits](docs/decisions/2026-12-05-request-timeout-and-sql-limits.md) | A request timeout, a short SQL connect timeout, and the limit of a frozen SQL Server | superseded by [postgresql-instead-of-sql-server](docs/decisions/2026-12-06-postgresql-instead-of-sql-server.md) | `test-unit`, `test-chaos`, `web-test` |
| [sbom-and-license-policy](docs/decisions/2026-12-05-sbom-and-license-policy.md) | A CycloneDX SBOM from Trivy, and every licence checked against a policy | accepted | `sbom`, `loop-test` |
| [scanners-cli-or-container](docs/decisions/2026-12-05-scanners-cli-or-container.md) | Security scanners: Semgrep, gitleaks and Trivy, CLI or container | accepted | `semgrep`, `gitleaks`, `trivy`, `api-build` |
| [skip-fails-in-ci](docs/decisions/2026-12-05-skip-fails-in-ci.md) | A SKIP is a failure in CI | accepted | - |
| [start-from-scratch](docs/decisions/2026-12-05-start-from-scratch.md) | Start from scratch with the practices of an earlier bootstrap | accepted | - |
| [telemetry-tested-against-a-catalog](docs/decisions/2026-12-05-telemetry-tested-against-a-catalog.md) | Telemetry is tested against a catalog | accepted | `test-functional` |
| [tests-on-microsoft-testing-platform](docs/decisions/2026-12-05-tests-on-microsoft-testing-platform.md) | Tests run on Microsoft.Testing.Platform, with coverlet.MTP | accepted | `test-unit`, `test-functional`, `api-coverage` |
| [vite-spa-instead-of-nextjs](docs/decisions/2026-12-05-vite-spa-instead-of-nextjs.md) | A Vite SPA instead of Next.js | accepted | `web-lint`, `web-test` |
| [a-circuit-breaker-around-smtp](docs/decisions/2026-12-06-a-circuit-breaker-around-smtp.md) | A circuit breaker around the SMTP send, with Polly | accepted | `test-unit` |
| [ci-in-two-stages](docs/decisions/2026-12-06-ci-in-two-stages.md) | CI in two stages: a commit stage of small checks with a ceiling, then the acceptance stage | accepted | `test-unit-small`, `health`, `loop-lint`, `loop-test` |
| [comments-expire](docs/decisions/2026-12-06-comments-expire.md) | No comments in the code, except one that expires | accepted | `api-build`, `test-analyzers`, `comments`, `loop-test` |
| [complexity-towards-seven](docs/decisions/2026-12-06-complexity-towards-seven.md) | Complexity: the gate drops from 15 to 10, and the methods over 7 only go down | accepted | `complexity`, `health` |
| [due-date-notices-from-a-job](docs/decisions/2026-12-06-due-date-notices-from-a-job.md) | Due-soon and overdue notices come from a job on a TimeProvider, once per due date | accepted | `test-unit`, `mutation-api`, `model` |
| [event-contracts-change-compatibly](docs/decisions/2026-12-06-event-contracts-change-compatibly.md) | An integration event changes only in ways its consumers can read, or gets a new versioned name | accepted | `model`, `loop-test` |
| [feature-flags-in-code](docs/decisions/2026-12-06-feature-flags-in-code.md) | Feature flags: a catalog in code, one gate, state from configuration | accepted | `flags`, `test-unit`, `test-functional`, `specs`, `e2e`, `model` |
| [flags-managed-from-a-screen](docs/decisions/2026-12-06-flags-managed-from-a-screen.md) | Feature flags: kinds, ops and permission state in the database, managed from a screen | accepted | `flags`, `test-unit`, `mutation-api`, `test-functional`, `test-architecture`, `model`, `web-test`, `e2e` |
| [flakiness-and-branch-life-watched](docs/decisions/2026-12-06-flakiness-and-branch-life-watched.md) | Flakiness and the life of branches, measured and watched before they are gated | accepted | `health`, `loop-test` |
| [glossaries-against-the-code](docs/decisions/2026-12-06-glossaries-against-the-code.md) | The glossaries against the code: a report now, blocking once its first findings are settled | accepted | `glossary`, `loop-test` |
| [idempotency-key-on-creating-posts](docs/decisions/2026-12-06-idempotency-key-on-creating-posts.md) | An Idempotency-Key on the POSTs that create, stored in the command's transaction | accepted | `api-build`, `test-analyzers`, `test-functional`, `test-chaos`, `model` |
| [no-effects-in-the-web](docs/decisions/2026-12-06-no-effects-in-the-web.md) | No effects in the web: useEffect is banned by the linter | accepted | `web-lint`, `web-test` |
| [nuget-locked-and-mapped](docs/decisions/2026-12-06-nuget-locked-and-mapped.md) | NuGet packages: lock files, one mapped source, and the assets each package needs | accepted | `api-restore`, `nuget`, `sbom` |
| [postgresql-instead-of-sql-server](docs/decisions/2026-12-06-postgresql-instead-of-sql-server.md) | PostgreSQL as the database, and what it brings that was made by hand | accepted | `api-build`, `test-unit`, `test-functional`, `test-chaos`, `specs`, `test-architecture`, `module-coupling`, `web-test`, `model`, `sbom`, `e2e`, `loop-test` |
| [practices-explain-the-why](docs/decisions/2026-12-06-practices-explain-the-why.md) | A practice sheet per practice: the reason behind it, and what makes it hold | accepted | `practices`, `loop-test`, `loop-lint` |
| [results-and-a-domain-without-primitives](docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md) | Result for expected failures, a domain without primitives, one door per aggregate | accepted | `api-build`, `test-analyzers`, `test-unit`, `test-functional`, `test-architecture`, `specs`, `sbom` |
| [sign-in-through-a-bff](docs/decisions/2026-12-06-sign-in-through-a-bff.md) | Sign-in through a BFF: Keycloak, sessions on the server, permissions in code | accepted | `api-build`, `test-analyzers`, `test-functional`, `test-architecture`, `specs`, `test-chaos`, `e2e`, `web-lint`, `web-test` |
| [use-cases-behind-decorators](docs/decisions/2026-12-06-use-cases-behind-decorators.md) | One file per use case, its handler behind a telemetry and a validation decorator, tested against a real database | accepted | `api-build`, `test-analyzers`, `test-architecture`, `test-unit`, `test-functional`, `specs`, `model`, `mutation-api`, `e2e` |

<!-- architecture-tables:decisions:end -->

## 10. Quality requirements

### Quality scenarios

Each scenario has the test that proves it. `docs/chaos.md` has the full table, with what the telemetry shows.

| Goal | Scenario | Expected | Test |
| --- | --- | --- | --- |
| Correct under failure | PostgreSQL stops while a person loads the lists | A 503 `urn:bootstrap:timeout` within the request timeout plus the connect timeout, and the API answers again after Start without a restart | `PostgresTests.While_PostgreSQL_is_stopped_the_api_answers_503_at_the_timeout_and_recovers_after_start` |
| Correct under failure | Mailpit stops, and a person completes an item | The API answers 200 at once, and the mail arrives once after Start | `NotificationsTests.While_Mailpit_is_stopped_completing_an_item_answers_at_once_and_the_mail_goes_out_once_after_start` |
| Correct under failure | Mailpit freezes during a send | The send gives up after `Notifications:SendTimeout`, and the dispatcher moves on to the next message | `NotificationsTests.While_Mailpit_is_paused_the_send_times_out_and_the_mail_goes_out_once_after_the_resume` |
| Correct under failure | An outbox row can't be read as its event | It is given up on its first attempt, and the messages behind it go out | `OutboxProcessorTests.A_poison_message_is_given_up_at_once_and_the_messages_behind_it_go_out` |
| Correct under failure | A request hangs | A 503 at the request timeout, and the web shows its error state | `ApiFaultTests.A_hang_longer_than_the_request_timeout_is_a_503_problem_at_the_timeout` |
| Changeable | A module's code sends SQL to another module's schema | PostgreSQL refuses it with SQLSTATE 42501 | `ModuleUserTests` |
| Changeable | A change adds an event path the model lacks | The trace test fails until `node scripts/model.mjs` runs | `ModelTraceTests` |
| Observable | A metric in the catalog is not emitted | The test fails | `TelemetryTests` |
| Secure by default | A request without a session, or without the permission | A 401 or a 403 problem, never a redirect. The fallback policy refuses an endpoint that doesn't declare a permission | `SessionTests`, `EndpointAuthorizationTests` |
| Secure by default | A form on another site posts to the API with the person's cookie | A 403 `urn:bootstrap:cross-site-request` before authentication | `SessionTests.A_request_from_another_site_cannot_change_anything` |
| Correct under failure | Keycloak freezes while people are signed in | They keep working; signing in is a 503 `urn:bootstrap:identity-provider-unavailable` | `KeycloakTests.While_Keycloak_is_paused_a_signed_in_user_keeps_working_and_signing_in_is_a_503_problem` |
| Secure by default | `Chaos:Enabled=true` outside Development | No fault middleware, and `/_chaos` is a 404 | `ChaosRegistrationTests.Chaos_exists_only_in_development_with_the_flag` |

### The checks

Every step of `node scripts/verify.mjs --list`, with its description, stage, mode and dependencies, generated:

<!-- architecture-tables:checks:start (generated by scripts/architecture-tables.mjs) -->

| Step | What it checks | Stage | Mode | Depends on |
| --- | --- | --- | --- | --- |
| `install` | `pnpm install --frozen-lockfile` | commit | blocking | - |
| `web-lint` | Biome: lint, format, cognitive complexity at most 15 | commit | blocking | `install` |
| `web-typecheck` | `tsc --noEmit` | commit | blocking | `install` |
| `web-fsd` | Steiger: FSD layers and public APIs | commit | blocking | `install` |
| `web-test` | Vitest with coverage, then the web floor in `quality.config.json` | commit | blocking | `install` |
| `web-build` | `vite build` | commit | blocking | `install` |
| `contrast` | The contrast table in `DESIGN.md` against `tokens.css` | commit | blocking | - |
| `api-restore` | `dotnet tool restore` and `dotnet restore` against the committed lock files (`--locked-mode`) | commit | blocking | - |
| `nuget` | The NuGet feeds are cleared and mapped, every project has a lock file, and every package is a library or a build package (`scripts/check-nuget.mjs`) | commit | blocking | - |
| `sonar-rules` | `sonar.globalconfig` is what `scripts/sonar-rules.mjs` writes, and no threshold in `SonarLint.xml` is higher than in the last commit | commit | blocking | `api-restore` |
| `api-build` | Release build, warnings as errors, code style enforced, curated analyzers | commit | blocking | `api-restore` |
| `test-unit-small` | The small unit tests, without a database: the projects ending in `.UnitTests`, leaving out the tests marked `Size=medium` or `Size=large` | commit | blocking | `api-build` |
| `test-unit` | Every unit test with coverage, the database ones against one PostgreSQL container, emptied with Respawn | acceptance | blocking | `api-build` |
| `test-architecture` | Architecture tests | commit | blocking | `api-build` |
| `test-analyzers` | The tests of the repository's analyzers, BOOT001 to BOOT005 and the rest | commit | blocking | `api-build` |
| `test-functional` | Every `*.FunctionalTests` project in parallel against one PostgreSQL container (one database each) and one Mailpit container, with coverage | acceptance | blocking | `api-build` |
| `specs` | The Gherkin scenarios of `tests/Bootstrap.Specs` against one PostgreSQL and one Mailpit container of their own. A missing or pending step fails, and so does an `@ignore`d scenario. Reports in `.verify/specs/` | acceptance | blocking | `api-build` |
| `test-chaos` | The chaos cases of `docs/chaos.md` against the AppHost that Aspire.Hosting.Testing starts, with its own PostgreSQL | acceptance | blocking | `api-build` |
| `api-coverage` | Merges the coverage and checks a floor per assembly | acceptance | blocking | `test-unit`, `test-functional` |
| `complexity` | Every API method: cyclomatic complexity at most 10, CRAP at most 30 | acceptance | blocking | `api-coverage` |
| `duplication` | jscpd: no clone of 10 lines and 70 tokens in `src` or `apps/web/src` | commit | blocking | `install` |
| `comments` | No comment in TypeScript, JavaScript, CSS or the analyzers' own C# unless it starts with `until YYYY-MM-DD: reason`, at most 90 days ahead; no `#pragma warning disable` there, and no `[SuppressMessage]` without a `Justification` anywhere | commit | blocking | - |
| `markdown` | markdownlint, with one paragraph per line (a term entry of a `GLOSSARY.md` keeps its three lines) | commit | blocking | `install` |
| `modules-diagram` | `docs/modules.mmd` and its copy here are what `scripts/modules-diagram.mjs` generates from the projects and `AppHost.cs` | commit | blocking | - |
| `architecture-tables` | The projects, the analyzers, the deployment resources, the decisions and these checks in `ARCHITECTURE.md` are what `scripts/architecture-tables.mjs` generates from `Bootstrap.slnx` and each project's `Description`, `Rules.cs` and the analyzer release files, `docs/model/model.json`, the decisions' frontmatter and `node scripts/verify.mjs --list` | commit | blocking | - |
| `model` | `docs/model/`, `docs/architecture/model.c4`, `docs/catalog/`, `docs/contracts/` and `GLOSSARY-MAP.md` are what `scripts/model.mjs` generates from the code and the glossaries, every module has a `GLOSSARY.md`, and the generated files pass `likec4 validate`, the EventCatalog linter and the JSON Schemas of OpenAPI and AsyncAPI | acceptance | blocking | `api-build`, `install` |
| `glossary` | Report only: the terms of each `GLOSSARY.md` in the code, and the domain types in the glossary | commit | report | - |
| `flags` | A release flag without a remove-by day, or a flag past its day, fails (`scripts/check-flags.mjs`) | commit | blocking | - |
| `module-coupling` | Report only: the share of the commits on `main` that touch each module and another one too | commit | report | - |
| `decisions` | Every decision in `docs/decisions/` has valid frontmatter: its id and date match the file name, its title is the H1, every step in `enforced-by` exists (or `unenforced-reason` says why none does), every `scope` glob matches a tracked file, and `supersedes` and `superseded-by` agree (`scripts/check-decisions.mjs`); an accepted decision cites only steps that exist, resources the AppHost declares and the pinned version of a package, and names SQL Server only if it supersedes another (`scripts/facts.mjs`) | commit | blocking | - |
| `practices` | A sheet in `docs/practices/` per accepted decision, with its parts and the rules, steps and decisions it cites (`scripts/check-practices.mjs`), and the same facts as an accepted decision (`scripts/facts.mjs`) | commit | blocking | - |
| `loop-lint` | The loop's own files: yamllint, `conductor validate`, the done schema and its examples (check-jsonschema), shellcheck, actionlint and zizmor, a slash command per skill | commit | blocking | - |
| `loop-test` | `node --test` over every `scripts/**/*.test.mjs`: the loop, the change checks, the decisions, practices and facts checks, the comments, the model views, the coupling report, the flags, the glossaries, health, nuget, public-ready, the site and the licence check, with fixture repositories, reports and a fixture model | commit | blocking | - |
| `change-checks` | No test lost by name, and no skip or `.only` added, against the merge base | commit | blocking | - |
| `agent-text` | The paths, steps and analyzer rules that `AGENTS.md`, the skills, the slash commands and the root docs cite exist, and each stays within its byte budget (`agentText` in `quality.config.json`), which only shrinks (`scripts/check-agent-text.mjs`) | commit | blocking | - |
| `pr-template` | `.github/pull_request_template.md` keeps Summary, Evidence (with a "Not run" list) and Merge Danger (door and what a bad merge breaks) | commit | blocking | - |
| `slopwatch` | dotnet-slopwatch over the C# and MSBuild files, with an empty baseline | commit | blocking | `api-restore` |
| `aislop` | aislop's `ai-slop` engine over the repository (`.aislop/config.yml`) | acceptance | blocking | - |
| `prose` | Vale with vale-ai-tells over the Markdown docs (`.vale.ini`) | commit | blocking | - |
| `slopcheck` | Every package that a doc or config installs exists on npm | commit | blocking | - |
| `ai-guard` | eslint-plugin-ai-guard's CLI over `apps/web`, failing on high | commit | blocking | - |
| `mutation-api` | Stryker.NET on the Todos domain, the outbox in BuildingBlocks, the Notifications domain and handler, and the Flags domain, its view and its definitions provider (`tests/Bootstrap.UnitTests/stryker-*.json`), one after the other, each with its break threshold, as many mutants at once as the machine has cores, built in a configuration of their own (`Mutation`) so they never write the Release output other steps run from | acceptance | blocking | `test-unit` |
| `mutation-web` | StrykerJS on the web (`apps/web/stryker.config.json`), with its break threshold, after `web-test` and alongside the API steps | acceptance | blocking | `web-test` |
| `e2e` | Playwright and axe (`apps/web/e2e/`) against the AppHost that `tests/Bootstrap.EndToEnd.Host` starts and stops | acceptance | blocking | `install`, `api-build`, `web-build` |
| `health` | Every signal of `scripts/health.mjs` against its floor in `health-baseline.json`, which only tightens; writes `docs/health/health.json` and the board | acceptance | blocking | `install`, `api-restore`, `web-test`, `api-coverage`, `complexity`, `duplication`, `mutation-api`, `mutation-web` |
| `semgrep` | Semgrep over the code with the default, C#, TypeScript and React rules; the CLI when installed (`mise install`), else its container | acceptance | blocking | - |
| `gitleaks` | gitleaks over the working tree for secrets; the CLI when installed (`mise install`), else its container | commit | blocking | - |
| `trivy` | Trivy over the dependencies, the misconfiguration and the secrets, failing on high and critical; the CLI when installed (`mise install`), else its container | acceptance | blocking | - |
| `sbom` | Trivy writes a CycloneDX SBOM of every NuGet and npm package to `.verify/sbom/`, and `scripts/check-licenses.mjs` checks each licence against `license-policy.json`: permissive or MPL-2.0, or an exception with its reason | acceptance | blocking | `install`, `api-restore` |
| `public-ready` | A license, a README line about it, none of the names of `scripts/public-ready/config.json` in the tree, its paths or the commit messages, and gitleaks over every commit of every ref | acceptance | blocking | - |

<!-- architecture-tables:checks:end -->

A step that cannot run here (no container runtime for the functional tests or a scanner) prints `SKIP` with the reason. When the `CI` environment variable is set, a `SKIP` fails the step instead. When the functional tests skip, the coverage and complexity steps skip too, since their numbers would be wrong. NuGet vulnerabilities are checked by the build itself (`NuGetAudit`, with warnings as errors).

The thresholds only tighten. A coverage floor in `quality.config.json` lower than in the last commit fails `web-test` or `api-coverage`, a floor in `health-baseline.json` looser than in the last commit fails `health`, and a Sonar threshold in `SonarLint.xml` higher than in the last commit fails `sonar-rules`.

## 11. Risks and technical debt

| Risk or debt | Effect | Where it is recorded | What would fix it |
| --- | --- | --- | --- |
| More than one replica | Migrations at startup suit one instance. The outbox dispatchers already claim with `FOR UPDATE SKIP LOCKED`, so they don't publish a message twice | `outbox-in-process`, `results-and-a-domain-without-primitives` | A migration job |
| Deploy credentials in the API | Each module runs on its own role, but the API's configuration also has the deploy credentials, since it migrates and creates the roles on start | `postgresql-instead-of-sql-server` | The migrations and the roles in a deploy step |
| The model knows the conventions | An event raised outside `Raise(new ...)`, a mapping outside a switch arm, or a side effect through an unknown sink is missing from the model. An endpoint's writes leave out updates and deletes | `one-model-from-the-code` | `ModelTraceTests` catches the runtime edges it misses |
| Telemetry checked by hand | In `docs/chaos.md`, only the latency and the error log lines are asserted. The rest of the telemetry column was read in the test runs' logs | `docs/chaos.md` | Assertions on the spans in the chaos tests |
| A handler bug retries | A handler that throws on every attempt for a reason other than its payload takes its eight attempts before it is given up | `notifications-under-chaos` | A list of exception types, which would drift |
| The purge scans | No index covers `ProcessedAt`. The retention scans the tables once an hour | `notifications-under-chaos` | An index on `ProcessedAt` and `ExecuteDeleteAsync` |
| Coupling without a threshold | Notifications and Flags have too few commits on `main` to tell a normal share of cross-module commits from a bad one | `postgresql-instead-of-sql-server` | A threshold once each module has a few dozen commits |
| DORA without floors | `main` has one week of merges and CI runs, so the DORA signals and the workflow's duration are reported but not gated | `health-and-dora-without-deployment`, `health-baseline.json` | Floors once `main` has a quarter of merges and CI runs |
| Flag state cached per instance | A flag saved on one instance is read from its cache by another for up to 30 seconds. A database that cannot be read turns every ops and permission flag off | `flags-managed-from-a-screen` | A HybridCache second level with a backplane; the kill switch in configuration turns a flag off everywhere meanwhile |
| Sessions in memory | The sessions are in the in-memory distributed cache: a restart signs everyone out, and a second instance would not know the first one's sessions | `sign-in-through-a-bff` | A shared `IDistributedCache` and Data Protection key ring |
| A preview integration | Aspire's Keycloak packages exist only as a preview, and `WithoutHttpsCertificate()` is experimental | `sign-in-through-a-bff`, `Directory.Packages.props` | The stable release, checked by the chaos and end-to-end steps |
| One catalog version | Every catalog resource is at 1.0.0 and has one owner team. A schema change shows in the diff, not in a version number | `one-model-from-the-code` | Event versioning and CODEOWNERS |

## 12. Glossary

| Term | Meaning |
| --- | --- |
| Module | A project `Bootstrap.Modules.<Name>` whose only public type is its `IModule` class, with its own schema, `DbContext` and migrations |
| Contracts | `Bootstrap.Modules.<Name>.Contracts`: the integration events a module publishes, the only module project another module may reference |
| Domain event | An event an entity raises inside its module (`ItemCompleted`) |
| Integration event | An event another module can read (`Completion`), mapped from a domain event in `SaveChanges` |
| Outbox | The table in the publisher's schema where integration events wait for the dispatcher, written in the transaction of the change |
| Inbox | The table in the consumer's schema that records each handled message, so a redelivery does nothing |
| Poison message | An outbox row whose payload doesn't read as its event type, given up on its first attempt |
| Context relationship | The pattern a downstream module declares for an upstream one: conformist, anti-corruption layer or customer-supplier |
| Deploy connection | `ConnectionStrings:bootstrap`, which migrates and creates the module roles |
| Module role | `ConnectionStrings:bootstrap-<schema>`, with rights on its module's schema only |
| The model | `docs/model/model.json`, extracted from the code, and the source of the generated views |
| Step | A check with an id in `scripts/verify.mjs`, run by `aspire do <id>` |
| SKIP | A step that can't run here, a failure when `CI` is set |
