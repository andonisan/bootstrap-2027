---
id: one-model-from-the-code
title: "One model is extracted from the code, and every architecture view is generated from it"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [model, api-build, loop-test, test-functional]
scope: ["tools/Bootstrap.Model/**", scripts/model.mjs, "scripts/model/**", scripts/ask.mjs, "docs/model/**", docs/architecture/model.c4, "docs/catalog/**"]
modules: [Todos, Notifications]
tags: [architecture, docs, messaging, agents]
---

# One model is extracted from the code, and every architecture view is generated from it

## Context

The repository had one generated diagram, `docs/modules.mmd`: projects, references and AppHost resources. The question an agent or a new person asks first is a different one: what happens when someone completes an item? The answer crosses an endpoint, a domain method, a domain event, its mapping in `SaveChanges`, the outbox table, the dispatcher, a handler in another module and a mail. A generic code graph stops at the outbox, because the hop is a type name stored in a table. Our conventions (`Raise`, `TodosIntegrationEvents.From`, `AddIntegrationEventHandler`) are what join the two halves, so the extractor has to know them. No .NET generator for EventCatalog exists. A spike before this milestone showed that an extractor of our own gives the same output on every run.

## Decision

- **`tools/Bootstrap.Model` reads the code with Roslyn through MSBuild.** It opens `Bootstrap.Server` and `Bootstrap.AppHost` with `MSBuildWorkspace` (Microsoft.CodeAnalysis.Workspaces.MSBuild 5.9.0, the Roslyn the analyzers already pin), so each compilation has the build's references, implicit usings and source generators. A load failure or a compile error stops it, with one exception. After loading, Roslyn shuts its BuildHost process down and gives it 500 ms to exit; when it takes longer, Roslyn logs "The BuildHost process is not responding" as an error, and `MSBuildWorkspace` reports that log line as a load failure. On a saturated CI runner (the `model` step starts with the tests, the chaos and e2e AppHosts and both mutation runs) that happened in three runs on 2026-12-06, always after every project had loaded. The extractor ignores that message only when every loaded project has documents and every project reference resolves to a loaded project; any other failure, or that message with a missing project, still stops it. No retry hides it. It is a project of the solution and builds with warnings as errors.
- **What it extracts, each with `path:line`:** the AppHost resources and their references; the modules, their schema and tables (from the model EF Core builds for each design-time factory); the endpoints with the route resolved through `MapGroup`, and what their handler reaches through the call graph, lambdas included: domain methods, domain events, the integration events they map to, the tables written; the integration events with their `[Description]` and a JSON Schema written by `IntegrationEventName.Json`, the outbox's own serializer options (BuildingBlocks gives the tool `InternalsVisibleTo`); the handlers, where each is registered, and the side effects they reach. A call through an interface reaches its implementations. A `DbSet` add, or a mapped entity created in its module's code (`new Item` in `TodoList.AddItem`), is a row added to its table, and an `SmtpClient` send is a mail. Last, the context-map relationships (see [the context map](2026-12-05-context-map-declared-in-code.md)).
- **`scripts/model.mjs` writes the model and its views.** It adds the decisions whose scope or modules match each module, event and handler, with the same rule as `check-decisions.mjs --for`, writes `docs/model/model.json`, and generates `docs/model/events.mmd`, `docs/model/context-map.mmd`, `docs/architecture/model.c4` (LikeC4: context, containers, modules) and `docs/catalog/` (EventCatalog files written with `@eventcatalog/sdk`: a domain and a service per module, each event with its schema, each schema as a data store). It also writes `GLOSSARY-MAP.md` from the glossaries written by hand next to each module (see [a glossary per context](2026-12-05-domain-glossaries.md)). Every fact in a view comes from the model.
- **`--check` is the gate.** It extracts and generates into a temporary folder, runs `likec4 validate --max-warnings 0` and `eventcatalog-linter --fail-on-warning`, and fails on any difference with the committed files. Its step is `model`. Besides it, `api-build` builds the extractor, `loop-test` runs the views' and the query CLI's tests against a fixture model, and `test-functional` compares a real trace with the model.
- **The model is held to a real trace.** `ModelTraceTests`, in the Todos functional tests, creates a list, adds an item assigned to `ines` and completes it, then reads the three traces: the tables each request inserts into, the events it sends (`process {Event}` spans), and what each dispatch inserts and mails. An edge the trace shows and `docs/model/model.json` lacks fails the test. An edge of the model that the run never took is an xUnit warning, since one run doesn't take every branch.
- **`scripts/ask.mjs` answers agents from the model:** `flow <event | route fragment>`, `who-handles <event>`, `events <module>` and `decisions <path>` (which runs `check-decisions.mjs --for`). Short answers, each line with `path:line`.
- **Only the files, never the site.** `@eventcatalog/sdk` and `@eventcatalog/linter` are MIT. The EventCatalog site, `@eventcatalog/core`, is BUSL-1.1 and is not a dependency. LikeC4 (MIT) is a dev dependency, pinned at 1.61.1.
- **`scripts/modules-diagram.mjs` stays.** It also draws the project references, which the model doesn't hold, and it writes the copy in `ARCHITECTURE.md`. The model now reads the AppHost through Roslyn, so the diagram can move onto it later. The regular expressions over `AppHost.cs` would go with that move.

## Consequences

- Changing an endpoint, a domain event, a mapping, a handler, an event's shape or a decision's scope changes the generated files, and `node scripts/model.mjs` has to run before the commit.
- The extractor knows the conventions. An event raised outside `Raise(new ...)`, a mapping written outside a switch arm, or a side effect through a sink it doesn't know is missing from the model. The functional test that compares a trace with the model catches the runtime edges it misses.
- Every catalog resource is at version 1.0.0 and owned by one team, `bootstrap-maintainers`: the repository has no CODEOWNERS and no event versioning yet. A schema change shows in the diff of `docs/catalog/`, not in a version number.
- An endpoint's `writes` lists the tables it adds rows to, its outbox included. It leaves out updates and deletes, which a change to a tracked entity makes without a call the extractor can see.
- A run takes about 8 seconds after the build, most of it loading the projects through MSBuild.
