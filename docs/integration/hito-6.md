# Integrating milestone 6: one model of the code

What the shared files need once the `hito-6` branch merges. This branch leaves `scripts/verify.mjs`, `CiPipeline.cs`, `AppHost.cs`, `AGENTS.md`, `ARCHITECTURE.md`, `README.md` and `quality.config.json` as they were. The decisions are `docs/decisions/2026-12-05-one-model-from-the-code.md`, `2026-12-05-context-map-declared-in-code.md`, `2026-12-05-module-boundaries.md` and `2026-12-05-architecture-in-arc42.md`.

## Shared files this branch did change

- `package.json` and `pnpm-lock.yaml`: `@eventcatalog/sdk` 2.33.0 (published 2026-11-20), `@eventcatalog/linter` 1.4.0 (2026-11-20) and `likec4` 1.61.1 (2026-11-23), all MIT dev dependencies. `@eventcatalog/core` (BUSL-1.1) is not a dependency.
- `Directory.Packages.props`: `Microsoft.CodeAnalysis.CSharp.Workspaces` and `Microsoft.CodeAnalysis.Workspaces.MSBuild` 5.9.0, the Roslyn version the analyzers already use.
- `Bootstrap.slnx`: a `/tools/` folder with `tools/Bootstrap.Model`.
- `src/Bootstrap.BuildingBlocks/Bootstrap.BuildingBlocks.csproj`: `InternalsVisibleTo` for `Bootstrap.Model`, which reads the outbox's serializer options.
- `docs/chaos.md`: the "Connect timeout for Notifications" row says that with a login per module each module has its own pool.

## Steps for `scripts/verify.mjs`

These entries go in `STEPS`, after `modules-diagram`. `CiPipeline.cs` picks them up from `--list` as it is. They use `run` and `verdict`, which the file already has.

```js
  {
    id: 'model', name: 'model: docs/model, the LikeC4 model and the event catalog match the code', dependsOn: ['api-build', 'install'],
    run: () => verdict(run('node', ['scripts/model.mjs', '--check', '--no-build'])),
  },
  { id: 'module-coupling', name: 'modules: commits that touch more than one module (report only)', run: () => verdict(run('node', ['scripts/check-module-coupling.mjs'])) },
```

| id | dependsOn | command |
| --- | --- | --- |
| `model` | `api-build`, `install` | `node scripts/model.mjs --check --no-build` |
| `module-coupling` | none | `node scripts/check-module-coupling.mjs` |

`model` runs the extractor that `api-build` built (Release), generates into a temporary folder, runs `likec4 validate --max-warnings 0` and `eventcatalog-linter --fail-on-warning`, and fails on any difference with the committed files. It takes about 10 seconds. `module-coupling` prints the report and exits 0 unless it cannot read the history. It has no threshold yet (see the module boundaries decision).

After the merge, add `model` to `enforced-by` in `docs/decisions/2026-12-05-one-model-from-the-code.md`, and change "Its step, `model`, is proposed in `docs/integration/hito-6.md`" to "Its step is `model`".

## The AppHost: a login per module (proposed, untested)

`aspire start` still runs every module on the deploy login. With these lines in `AppHost.cs`, the API gets a connection string per module, and `ModuleSqlUser` creates the logins on the first start. Not run here: check that SqlClient keeps the last `User ID` and `Password` of the string, and that the generated password meets the SQL Server policy.

```csharp
var todosSqlPassword = builder.AddParameter("todos-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var notificationsSqlPassword = builder.AddParameter("notifications-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);

// on the api resource, after .WithReference(database)
    .WithEnvironment("ConnectionStrings__bootstrap-todos",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_todos;Password={todosSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-notifications",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_notifications;Password={notificationsSqlPassword}"))
```

Then `modules-diagram` regenerates `docs/modules.mmd`, and `node scripts/model.mjs` regenerates the model, since both read the AppHost.

## ARCHITECTURE.md

The arc42 version replaces the file:

```bash
cp docs/architecture/ARCHITECTURE.arc42.md ARCHITECTURE.md
git rm docs/architecture/ARCHITECTURE.arc42.md
node scripts/modules-diagram.mjs --check
```

Then change the decision's `status` to `accepted` and its `scope` to `[ARCHITECTURE.md]`, and remove its "It is a proposal until it replaces the file" bullet. Add the `model` and `module-coupling` rows to the steps table in section 10:

```markdown
| `model` | `docs/model/`, `docs/architecture/model.c4` and `docs/catalog/` are what `scripts/model.mjs` generates from the code, and pass `likec4 validate` and the EventCatalog linter |
| `module-coupling` | Report only: the share of the commits on `main` that touch each module and another one too |
```

If the arc42 version doesn't land, these are the facts `ARCHITECTURE.md` lacks today: the `tools/Bootstrap.Model` row in the projects table; `ContextRelationship`, module connections and SQL logins in the BuildingBlocks row; in the architecture tests paragraph, "the declared context map matching the references, and no module injecting another module's `DbContext`"; in "Adding a module", declaring the relationship and reading connections with `ModuleConnection<TContext>.From`, plus a last step, "Run `node scripts/model.mjs` and commit the regenerated model and views"; and a line under "Events between modules" that links `docs/model/events.mmd`, `docs/catalog/` and `node scripts/ask.mjs flow`.

## AGENTS.md

Lines for the `Commands` block:

```bash
node scripts/model.mjs                  # extract the model from the code and rewrite docs/model, docs/architecture/model.c4 and docs/catalog
node scripts/model.mjs --check          # the same into a temporary folder, validated, and a failure on any difference
node scripts/ask.mjs flow <event | route>       # what an endpoint or event sets off, each step with its file and line
node scripts/ask.mjs who-handles <event>        # the handlers of an integration event, where they are registered and their side effects
node scripts/ask.mjs events <module>            # what a module raises, publishes and handles
node scripts/ask.mjs decisions <path>           # the decisions for a file or folder
node scripts/check-module-coupling.mjs  # per module, the share of commits on main that touch another module too
```

Replace the `modules-diagram` line's comment with "rewrite docs/modules.mmd and its copy in ARCHITECTURE.md after changing projects or the AppHost".

Rows for `Where things are`:

```markdown
| The model of the code and the views generated from it | `docs/model/model.json`, `docs/model/*.mmd`, `docs/architecture/model.c4`, `docs/catalog/`; written by `scripts/model.mjs` from `tools/Bootstrap.Model` |
| What an endpoint or an event sets off, with file and line | `node scripts/ask.mjs flow <event or route>` |
| The context map (which module is downstream of which, and with what pattern) | `[assembly: ContextRelationship]` in each downstream module, checked by `tests/Bootstrap.ArchitectureTests/ContextMapTests.cs`; drawn in `docs/model/context-map.mmd` |
| The module logins and their rights | `src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs`, `ModuleSqlUser.cs`; proved by `ModuleUserTests` |
```

A rule, after "Modules talk through events":

```markdown
- **The model follows the code.** A change to an endpoint, a domain event, a mapping, a handler, an event's shape or a decision's scope runs `node scripts/model.mjs` before the commit. `aspire do model` fails on a stale model.
```

## README.md

A milestone line:

```markdown
6. **One model:** a model extracted from the code with Roslyn, and the views generated from it: the event flow, the context map, a LikeC4 model and an event catalog. `node scripts/ask.mjs` answers from it, a trace test holds it to the running app, and each module has its own SQL Server login.
```

## Not proposed: ProductShape

`@prodshape/cli` 0.26.1 (Apache-2.0, published 2026-11-14) was tried outside the repository with four rules from this app. It checks that a Markdown or YAML document still cites the current text of a rule. It doesn't check a rule's link to a C# test or a decision: a renamed test, a changed line and a missing file all passed. That link was the reason to try it. It is not added.
