# AGENTS.md

How to work in this repository, for people and for agents alike. This file is an index. Each rule is written in one place and linked from here.

## What this is

`bootstrap-2027` is a working app, Bootstrap: task lists (`Todos`) whose changes notify people through an outbox (`Notifications`). It is meant to be copied to start a new repository. The year is in the repository name only. Namespaces are `Bootstrap.*`.

## Commands

```bash
mise install                            # every tool, pinned in mise.toml
aspire start                            # SQL Server, Mailpit, the API and the web, with the dashboard
aspire stop                             # stops it
Observability__Grafana=true aspire start   # also an OpenTelemetry Collector, Prometheus with the alerts, and Grafana with the dashboards
aspire do ci                            # every check, in parallel; what must pass before a merge
aspire do <step>                        # one check and the steps it needs; node scripts/verify.mjs --list lists them
node scripts/verify.mjs                 # every check, in order, with a summary and timings
node scripts/verify.mjs --step <step>   # one check alone, the way aspire do runs it
dotnet test --project tests/Bootstrap.ChaosTests   # the chaos cases of docs/chaos.md, against the AppHost (needs a container runtime)
E2E_BASE_URL=<web url> E2E_MAILPIT_URL=<mailpit http url> pnpm --filter @bootstrap/web exec playwright test   # the e2e tests against a running app
node scripts/sonar-rules.mjs            # rewrite sonar.globalconfig after changing its rules or the package
node scripts/modules-diagram.mjs        # rewrite docs/modules.mmd and its copy in ARCHITECTURE.md after changing projects
node scripts/check-observability.mjs    # the telemetry catalog, the dashboards, the alert rules and their tests
node scripts/check-decisions.mjs        # the decisions' frontmatter: fields, enforcing steps, scopes, supersession
node scripts/check-decisions.mjs --for <path>   # the decisions that govern a file or folder: id, status, title, file
node scripts/check-change.mjs --base <ref> [--seam <file>]   # tests touched, lost or skipped, and paths outside the declared ones
node scripts/lint-loop.mjs              # yamllint, conductor validate, schemas, shellcheck, actionlint for the loop's files
node scripts/loop/run.mjs <issue> [--dry-run]      # the issue loop for one issue, in its own worktree; nothing reaches the tracker
node scripts/loop/publish.mjs <issue> [--apply]    # what the loop proposes for the tracker; --apply writes it with your gh
dotnet ef migrations add <Name> -p src/Modules/<Module>/Bootstrap.Modules.<Module> -s src/Modules/<Module>/Bootstrap.Modules.<Module> -o Persistence/Migrations
```

Before calling a change done: `aspire do ci` is green. A step that cannot run here prints SKIP with the reason. With `CI` set, as in CI, a SKIP fails (`CI=1 aspire do ci` shows what CI would say).

## Rules

- **A piece enters with its check.** Every addition to the repository comes with the step in `aspire do ci` that fails when it breaks. A rule written only in prose is a wish.
- **Agents propose, scripts write.** An agent in the issue loop writes files in `.loop/<n>/` and ends with a done record (`.agents/schemas/done.v1.json`). Only `scripts/loop/publish.mjs`, run by a person, writes to the tracker or pushes.
- **Warnings are errors**, from the first commit. Analyzer rules are curated in one file. A suppression states its reason on the same line.
- **The checks only tighten.** A threshold, a floor or a baseline is never loosened to go green.
- **Modules talk through events.** A module never references another module's internals; it publishes an integration event through its outbox, and the other module reacts.
- **The module for tasks is `Todos`, not `Tasks`**, which would clash with `System.Threading.Tasks`.
- **No dependency on a company platform.** Everything here is this repository's own or a public open-source package.
- **Commit messages in Spanish; code, comments, docs and identifiers in English.**

## Where things are

| For | Look at |
| --- | --- |
| The decisions behind the repository | `docs/decisions/`, each with frontmatter (status, the steps that enforce it, the paths it governs). Before changing a path, run `node scripts/check-decisions.mjs --for <path>` and read the decisions it lists |
| The tools and their versions | `mise.toml`, `global.json`, `Directory.Packages.props`, `package.json` files |
| Modules, layers, how a module is added, the pipeline | `ARCHITECTURE.md` |
| Design tokens, their contrast and the components | `DESIGN.md`, `apps/web/src/app/styles/tokens.css`, `apps/web/src/shared/ui/` |
| What runs with `aspire start` | `src/Bootstrap.AppHost/AppHost.cs` |
| The API host and its modules | `src/Bootstrap.Server/Program.cs`, `src/Modules/` |
| The Todos domain | `src/Modules/Todos/Bootstrap.Modules.Todos/Domain/` |
| The events Todos publishes | `src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/`, mapped from domain events in `Persistence/TodosIntegrationEvents.cs` |
| The outbox, the inbox and the dispatcher | `src/Bootstrap.BuildingBlocks/Messaging/`; how events flow, in `ARCHITECTURE.md` |
| The Notifications module and its mail | `src/Modules/Notifications/Bootstrap.Modules.Notifications/` (`Handlers/NotifyAssignee.cs`, `Email/`) |
| The mail that was sent | Mailpit, the `mailpit` resource in the Aspire dashboard |
| The web app | `apps/web/src/` (FSD layers: `app`, `pages`, `features`, `entities`, `shared`) |
| Every check and its dependencies | `scripts/verify.mjs`; `src/Bootstrap.AppHost/CiPipeline.cs` registers them |
| Analyzer rules | `code-patterns.globalconfig` (Meziantou, Roslynator), `scripts/sonar-rules.mjs` (writes `sonar.globalconfig`), `SonarLint.xml` (thresholds) |
| The repository's own analyzers (BOOT001, BOOT002, BOOT003) and their exemptions (composition root, test code) | `src/Bootstrap.Analyzers/`, `.editorconfig` |
| The module diagram | `docs/modules.mmd`, written by `scripts/modules-diagram.mjs` |
| The pull request template | `.github/pull_request_template.md`, checked by `scripts/check-pr-template.mjs` |
| Build settings for every project | `Directory.Build.props`, `.editorconfig` |
| Coverage floors | `quality.config.json`, checked by `scripts/check-coverage.mjs` |
| The other gates | `scripts/check-complexity.mjs`, `.jscpd.json`, `scripts/check-comments.mjs`, `scripts/check-contrast.mjs`, `.markdownlint-cli2.jsonc` |
| Anti-slop tools and their settings | `.slopwatch/baseline.json`, `.aislop/config.yml`, `.vale.ini`, the `NPX` pins in `scripts/verify.mjs` |
| End-to-end tests | `apps/web/e2e/`, `apps/web/playwright.config.ts`, and `tests/Bootstrap.EndToEnd.Host`, which starts the app for them |
| Mutation testing | `tests/Bootstrap.UnitTests/stryker-config.json` (Todos), `stryker-messaging.json` (the outbox), `stryker-notifications.json`, `apps/web/stryker.config.json` |
| Tests | `tests/` (unit, architecture, one functional project per module), `apps/web/src/**/*.test.ts(x)` and `apps/web/e2e/` |
| The telemetry the API promises (metrics, labels, spans) | `observability/telemetry-catalog.json`, proved by `tests/Bootstrap.Modules.Todos.FunctionalTests/TelemetryTests.cs` |
| Dashboards, alert rules and their tests, the collector and Prometheus config | `observability/`, checked by `scripts/check-observability.mjs` |
| The opt-in Grafana stack | `src/Bootstrap.AppHost/Observability.cs` |
| A module's spans and metrics | `src/Modules/<Module>/Bootstrap.Modules.<Module>/Telemetry/` |
| The agent skills (`refine`, `propose`, `implement`, `review-diff`, `retro`) and their rules | `.agents/README.md`, `.agents/skills/<name>/SKILL.md` (open skill format, any agent reads them); Claude Code's slash commands in `.claude/commands/`; Conductor loads the folder through `runtime.skills` |
| The issue loop | `.conductor/workflows/issue-loop.yaml`, `scripts/loop/` |
| Change checks (tests touched, lost or skipped, outside the declared paths) | `scripts/check-change.mjs`, `scripts/change/` |
| The chaos cases: what breaks, how to trigger it, what the user sees and the test | `docs/chaos.md`, the commands in `src/Bootstrap.AppHost/Chaos.cs`, the API's switch in `src/Bootstrap.BuildingBlocks/Chaos/`, the tests in `tests/Bootstrap.ChaosTests` |
