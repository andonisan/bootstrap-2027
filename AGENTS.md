# AGENTS.md

How to work in this repository, for people and for agents alike. This file is an index. Each rule is written in one place and linked from here.

## What this is

`bootstrap-2027` is a working app, Bootstrap: task lists (`Todos`) whose changes notify people through an outbox (`Notifications`), and feature flags an admin sets at `/admin/flags` (`Flags`). It is meant to be copied to start a new repository. The year is in the repository name only. Namespaces are `Bootstrap.*`.

## Commands

```bash
mise install                            # every tool listed in mise.toml
aspire start                            # PostgreSQL, Mailpit, Keycloak, the API and the web, with the dashboard
aspire stop                             # stops it
aspire do ci                            # every check, in parallel; what must pass before a merge
aspire do commit-stage                  # the commit stage alone: build, small tests, analyzers, lint (minutes)
aspire do acceptance-stage              # the acceptance stage: medium and large tests, mutation, e2e, chaos, model, security, health
aspire do <step>                        # one check and the steps it needs; node scripts/verify.mjs --list lists them
node scripts/verify.mjs                 # every check, in order, with a summary and timings
node scripts/verify.mjs --step <step>   # one check alone, the way aspire do runs it
dotnet test --project tests/Bootstrap.ChaosTests   # the chaos cases of docs/chaos.md, against the AppHost (needs a container runtime)
node scripts/verify.mjs --step test-unit   # the unit tests, the database ones against a PostgreSQL of their own, emptied with Respawn
node scripts/verify.mjs --step specs    # the Gherkin scenarios of tests/Bootstrap.Specs, with a PostgreSQL and a Mailpit of their own
node scripts/verify.mjs --step sbom     # the CycloneDX SBOM in .verify/sbom/, and every licence against license-policy.json
E2E_BASE_URL=<web url> E2E_MAILPIT_URL=<mailpit http url> pnpm --filter @bootstrap/web exec playwright test   # the e2e tests against a running app
node scripts/sonar-rules.mjs            # rewrite sonar.globalconfig after changing its rules or the package
node scripts/modules-diagram.mjs        # rewrite docs/modules.mmd and its copy in ARCHITECTURE.md after changing projects or the AppHost
node scripts/architecture-tables.mjs    # rewrite ARCHITECTURE.md's tables of projects, analyzers, resources, decisions and checks from their sources
node scripts/model.mjs                  # extract the model from the code and rewrite docs/model, docs/architecture/model.c4, docs/catalog, docs/contracts and GLOSSARY-MAP.md
node scripts/model.mjs --check          # the same into a temporary folder, validated, and a failure on any difference
node scripts/ask.mjs flow <event | route>       # what an endpoint or event sets off, each step with its file and line
node scripts/ask.mjs who-handles <event>        # the handlers of an integration event, where they are registered and their side effects
node scripts/ask.mjs events <module>            # what a module raises, publishes and handles
node scripts/ask.mjs decisions <path>           # the decisions for a file or folder
node scripts/check-module-coupling.mjs  # per module, the share of commits on main that touch another module too
node scripts/health.mjs                 # the project's health against health-baseline.json; writes docs/health/index.html
node scripts/health.mjs --raise         # also move each floor to what was measured, when it is better (never looser)
node scripts/site.mjs                   # the public site in _site/: the dashboard, the health board, the LikeC4 views, the event catalog and the contracts (after aspire do ci)
node scripts/check-public-ready.mjs     # license, names that must not be public, and gitleaks over the whole history
node scripts/check-decisions.mjs        # the decisions' frontmatter: fields, enforcing steps, scopes, supersession
node scripts/check-decisions.mjs --for <path>   # the decisions that govern a file or folder: id, status, title, file
node scripts/check-practices.mjs        # a practice sheet per accepted decision, with its parts and the rules, steps and decisions it cites
node scripts/check-practices.mjs --find <text>  # the sheets that explain a rule, a step, a decision or a path: why it is done this way
node scripts/check-flags.mjs            # every release flag has a remove-by day, and no flag is past its day
node scripts/check-change.mjs --base <ref> [--seam <file>]   # tests touched, lost or skipped, and paths outside the declared ones
node scripts/lint-loop.mjs              # yamllint, conductor validate, schemas, shellcheck, actionlint for the loop's files
node scripts/loop/run.mjs <issue> [--dry-run]      # the issue loop for one issue, in its own worktree; nothing reaches the tracker
node scripts/loop/publish.mjs <issue> [--apply]    # what the loop proposes for the tracker; --apply writes it with your gh
dotnet ef migrations add <Name> -p src/Modules/<Module>/Bootstrap.Modules.<Module> -s src/Modules/<Module>/Bootstrap.Modules.<Module> -o Persistence/Migrations
```

Before calling a change done: `aspire do ci` is green. A step that cannot run here prints SKIP with the reason. With `CI` set, as in CI, a SKIP fails (`CI=1 aspire do ci` shows what CI would say). CI (`.github/workflows/ci.yml`) runs the same steps on every pull request and push to main, with `CI` set, in two jobs: `aspire do commit-stage`, then `aspire do acceptance-stage` once it passed.

## Rules

- **A piece enters with its check.** Every addition to the repository comes with the step in `aspire do ci` that fails when it breaks. A rule written only in prose is a wish.
- **Agents propose, scripts write.** An agent in the issue loop writes files in `.loop/<n>/` and ends with a done record (`.agents/schemas/done.v1.json`). Only `scripts/loop/publish.mjs`, run by a person, writes to the tracker or pushes.
- **Warnings are errors**, from the first commit. Analyzer rules are curated in `code-patterns.globalconfig`, `sonar.globalconfig` (written by `scripts/sonar-rules.mjs`), `SonarLint.xml` and `.editorconfig`. A suppression keeps its reason as data: `[SuppressMessage(..., Justification = "...")]`, or a severity in `.editorconfig` with its reason in a decision. No `#pragma warning disable` (BOOT005).
- **The checks only tighten.** A threshold, a floor or a baseline is never loosened to go green.
- **Modules talk through events.** A module never references another module's internals; it publishes an integration event through its outbox, and the other module reacts.
- **The model follows the code.** A change to an endpoint, a domain event, a mapping, a handler, an event's shape or a decision's scope runs `node scripts/model.mjs` before the commit. `aspire do model` fails on a stale model, stale contracts, a stale `GLOSSARY-MAP.md` or a module without a `GLOSSARY.md`.
- **The module for tasks is `Todos`, not `Tasks`**, which would clash with `System.Threading.Tasks`.
- **No dependency on a company platform.** Everything here is this repository's own or a public open-source package.
- **No comments in the code, except one that expires.** Names and tests say what the code does. The why goes to a decision, a practice sheet, a glossary, a script's `--help` or the commit. A temporary comment starts with `// until YYYY-MM-DD: reason`, at most 90 days ahead, and fails the build after that day (BOOT004 in C#, the `comments` step elsewhere). [Why](docs/practices/comments-expire.md).
- **Commit messages in Spanish; code, docs and identifiers in English.**

## Where things are

| For | Look at |
| --- | --- |
| The decisions behind the repository | `docs/decisions/`, each with frontmatter (status, the steps that enforce it, the paths it governs). Before changing a path, run `node scripts/check-decisions.mjs --for <path>` and read the decisions it lists |
| The reason behind each practice, what enforces it, where it comes from, and how to take it to another repository | `docs/practices/`, one sheet per practice, each linking its decision. `docs/practices/README.md` explains the sheet. `/why <rule, step or path>` (`.agents/skills/why/`) answers from them |
| The tools and their versions | `mise.toml`, `global.json`, `Directory.Packages.props`, `package.json` files |
| Modules, layers, how a module is added, the pipeline | `ARCHITECTURE.md` |
| Design tokens, their contrast and the components | `DESIGN.md`, `apps/web/src/app/styles/tokens.css`, `apps/web/src/shared/ui/` |
| What runs with `aspire start` | `src/Bootstrap.AppHost/AppHost.cs` |
| The domain's words, before reading a module's code | `GLOSSARY-MAP.md` (the contexts and how they relate, generated by `node scripts/model.mjs`, never edited by hand), then `src/Modules/<Name>/GLOSSARY.md` (written by hand, in the `domain-modeling` format of [mattpocock/skills](https://github.com/mattpocock/skills)). The glossaries grow with his `/grill-with-docs` and `/domain-modeling`, installed from that repository |
| The API host and its modules | `src/Bootstrap.Server/Program.cs`, `src/Modules/` |
| The Todos domain | `src/Modules/Todos/Bootstrap.Modules.Todos/Domain/` |
| The events Todos publishes | `src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/`, mapped from domain events in `Persistence/TodosIntegrationEvents.cs` |
| The outbox, the inbox and the dispatcher | `src/Bootstrap.BuildingBlocks/Messaging/`; how events flow, in `ARCHITECTURE.md` |
| The Notifications module and its mail | `src/Modules/Notifications/Bootstrap.Modules.Notifications/` (`Handlers/NotifyAssignee.cs`, `Mail/`) |
| The mail that was sent | Mailpit, the `mailpit` resource in the Aspire dashboard |
| The web app | `apps/web/src/` (FSD layers: `app`, `pages`, `features`, `entities`, `shared`) |
| Every check and its dependencies | `scripts/verify.mjs`; `src/Bootstrap.AppHost/CiPipeline.cs` registers them |
| CI | `.github/workflows/ci.yml`: the commit stage, then the acceptance stage, which uploads the reports health reads, and on `main` two jobs that build and deploy the site; the stage of each step is in `scripts/verify.mjs` |
| Test sizes (small, medium, large) | `<TestSize>` in each `tests/*/*.csproj`, `[Trait("Size", "medium")]` on the database tests of `Bootstrap.UnitTests`; why, in `docs/decisions/2026-12-06-ci-in-two-stages.md` |
| Where packages come from and what they may do | `nuget.config`, the `packages.lock.json` of each project, `Directory.Build.targets`, `scripts/check-nuget.mjs` |
| The public site (`https://andonisan.github.io/bootstrap-2027/`) | `scripts/site.mjs`, `scripts/site/dashboard.mjs` (the dashboard, its views and its step groups), `shell.mjs` (its styles and script), `gherkin.mjs`, `supply.mjs` and `catalog.mjs` next to it |
| The project's health, its floors and its board | `scripts/health.mjs`, `scripts/health/`, `health-baseline.json`; the board is `docs/health/index.html`, generated, and a CI artifact |
| The mode of each check, the modes expected and the gaps | `mode` on a step of `scripts/verify.mjs`, `expectedModes` in `health-baseline.json`, `scripts/health/modes.mjs` |
| The trend of each signal and the AI share | `/health/history.json` on the site (`scripts/health/trend.mjs`, extended by `scripts/site.mjs --history`), `scripts/health/ai.mjs` |
| What must hold before the repository is public | `scripts/check-public-ready.mjs`, the names in `scripts/public-ready/config.json`, `LICENSE` |
| Analyzer rules | `code-patterns.globalconfig` (Meziantou, Roslynator), `scripts/sonar-rules.mjs` (writes `sonar.globalconfig`), `SonarLint.xml` (thresholds) |
| The repository's own analyzers (BOOT001 to BOOT005, OPT001, DDD001, DDD002, CQS002 to CQS013) and their exemptions (composition root, test code) | `src/Bootstrap.Analyzers/`, `.editorconfig` |
| The APIs no project may call (RS0030: the system clock, `Stopwatch.StartNew`, `Task.Delay` without a `TimeProvider`) | `BannedSymbols.txt` |
| Result, Error and their translation to HTTP; typed ids and value objects | `src/Bootstrap.BuildingBlocks/Results/`, `Http/ResultHttp.cs`, `Domain/`; why, in `docs/decisions/2026-12-06-results-and-a-domain-without-primitives.md` |
| The module diagram | `docs/modules.mmd`, written by `scripts/modules-diagram.mjs` |
| The model of the code and the views generated from it | `docs/model/model.json`, `docs/model/*.mmd`, `docs/architecture/model.c4`, `docs/catalog/`, `GLOSSARY-MAP.md`; written by `scripts/model.mjs` from `tools/Bootstrap.Model` and the glossaries |
| The contracts: the HTTP API (OpenAPI) and the integration events (AsyncAPI) | `docs/contracts/openapi.json`, written by a Release build of `src/Bootstrap.Server` and copied by `scripts/model.mjs`; `docs/contracts/asyncapi.json`, written by `scripts/model/contracts.mjs` from the model |
| What an endpoint or an event sets off, with file and line | `node scripts/ask.mjs flow <event or route>` |
| The context map (which module is downstream of which, and with what pattern) | `[assembly: ContextRelationship]` in each downstream module, checked by `tests/Bootstrap.ArchitectureTests/ContextMapTests.cs`; drawn in `docs/model/context-map.mmd` |
| The module roles and their rights | `src/Bootstrap.BuildingBlocks/Persistence/ModuleConnection.cs`, `ModuleRole.cs`; the passwords are parameters in `src/Bootstrap.AppHost/AppHost.cs`; proved by `ModuleUserTests` |
| The pull request template | `.github/pull_request_template.md`, checked by `scripts/check-pr-template.mjs` |
| Build settings for every project | `Directory.Build.props`, `.editorconfig` |
| Coverage floors | Two: `quality.config.json` (fixed floors, checked by `scripts/check-coverage.mjs`) and `health-baseline.json` (the measured floors that only rise) |
| The other gates | `scripts/check-complexity.mjs`, `.jscpd.json`, `scripts/check-comments.mjs` (`--help`), `scripts/check-contrast.mjs`, `.markdownlint-cli2.jsonc` |
| Anti-slop tools and their settings | `.slopwatch/baseline.json`, `.aislop/config.yml`, `.vale.ini`, the `NPX` pins in `scripts/verify.mjs` |
| End-to-end tests | `apps/web/e2e/`, `apps/web/playwright.config.ts`, and `tests/Bootstrap.EndToEnd.Host`, which starts the app for them |
| Mutation testing | `tests/Bootstrap.UnitTests/stryker-config.json` (Todos), `stryker-messaging.json` (the outbox), `stryker-notifications.json`, `stryker-flags.json`, `apps/web/stryker.config.json` |
| Tests | `tests/` (unit, architecture, one functional project per module, the specifications), `apps/web/src/**/*.test.ts(x)` and `apps/web/e2e/` |
| The behaviour of the app in plain language | `tests/Bootstrap.Specs/Features/*.feature`, run by Reqnroll; the steps in `tests/Bootstrap.Specs/Steps/` |
| The SBOM and the licences allowed, with each exception and its reason | `.verify/sbom/` after `node scripts/verify.mjs --step sbom`; `license-policy.json`, checked by `scripts/check-licenses.mjs` |
| The telemetry the API promises (metrics with type, unit and labels; spans) | `observability/telemetry-catalog.json`, proved by `tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs` |
| Traces, logs and metrics while the app runs | The Aspire dashboard that `aspire start` opens; there is no other observability stack |
| A module's spans and metrics | `src/Modules/<Module>/Bootstrap.Modules.<Module>/Telemetry/` |
| The agent skills (`refine`, `propose`, `implement`, `review-diff`, `retro`, and `add-a-slice` and `why` outside the loop) and their rules | `.agents/README.md`, `.agents/skills/<name>/SKILL.md` (open skill format, any agent reads them); Claude Code's slash commands in `.claude/commands/`; Conductor loads the folder through `runtime.skills` |
| The issue loop | `.conductor/workflows/issue-loop.yaml`, `scripts/loop/` |
| Change checks (tests touched, lost or skipped, outside the declared paths) | `scripts/check-change.mjs`, `scripts/change/` |
| Feature flags: the catalog and its kinds, the gate, the kill switch and the remove-by check | `src/Bootstrap.BuildingBlocks/Features/` (`IFlagGate`, `RequireFlag`, `GET /api/features`), each module's `Features/` folder, `useFlag` in `apps/web/src/shared/api/features.ts`, `scripts/check-flags.mjs`; why, in `docs/decisions/2026-12-06-feature-flags-in-code.md` |
| Feature flags managed from a screen: the stored state of ops and permission flags, the admin API, the audit and the screen | `src/Modules/Flags/`, `apps/web/src/pages/flags/` (`/admin/flags`), `e2e/flags.spec.ts`; why, in `docs/decisions/2026-12-06-flags-managed-from-a-screen.md` |
| Sign-in, the session, permissions and rate limits | `src/Bootstrap.Server/Auth/` (the BFF: `/auth/login`, `/auth/logout`, `/auth/user`, the sessions on the server, the cross-site check), `src/Bootstrap.BuildingBlocks/Authorization/` (`RequirePermission`, the catalog), each module's `Features/<Module>Permissions.cs`, `src/Bootstrap.BuildingBlocks/RateLimiting/`, the development realm and its two test users in `src/Bootstrap.AppHost/Realms/bootstrap.json`, `apps/web/src/shared/api/session.ts`, and the test sessions in `tests/Shared/TestSessions.cs`; why, in `docs/decisions/2026-12-06-sign-in-through-a-bff.md` |
| The chaos cases: what breaks, how to trigger it, what the user sees and the test | `docs/chaos.md`, the commands in `src/Bootstrap.AppHost/Chaos.cs`, the API's switch in `src/Bootstrap.BuildingBlocks/Chaos/`, the tests in `tests/Bootstrap.ChaosTests` |
