# bootstrap-2027

A working app to start a new repository from: a task list whose changes notify people through an outbox. It is the 2027 edition; each year gets its own repository, and the year appears nowhere in the code.

- **Backend:** .NET 11, a modular monolith (`Bootstrap.*`), orchestrated with Aspire 17.
- **Frontend:** a React app in `apps/web`.
- **One command to run it:** `aspire start`. **One command to check it:** `aspire do ci`.

## Setup

```bash
mise install
aspire start
```

`aspire start`, the functional tests and the specifications need a container runtime: Docker or Podman.

CI runs the same `aspire do ci` on every pull request and push to `main` (`.github/workflows/ci.yml`). `node scripts/health.mjs` writes the project's health board to `docs/health/index.html`.

## Milestones

The app grows in steps, each one a tag:

1. **Todos:** lists and items, with due dates and assignees.
2. **Notifications:** the Todos module publishes events through an outbox; a worker turns them into mail, visible in Mailpit.
3. **Observability:** metrics with telemetry tests (outbox lag, mails sent and failed), read in the Aspire dashboard.
4. **Chaos:** Aspire commands that break things (Mailpit down, lost or duplicated messages, a stopped worker), with a table of cases: the question, what breaks, and the behaviour before and after.
5. **The issue loop:** Conductor takes an issue through its stages, from refining it to a reviewed change, with each stage's contract in `scripts/loop/stages.mjs`, and checks the change for lost or skipped tests. Only a person publishes to the tracker.
6. **One model:** a model extracted from the code with Roslyn, and the views generated from it: the event flow, the context map, a LikeC4 model, an event catalog, and the contracts: OpenAPI for the HTTP API, written by ASP.NET Core on build, and AsyncAPI for the integration events, and `GLOSSARY-MAP.md`, the map of the glossaries written by hand next to each module, in the `domain-modeling` format of [mattpocock/skills](https://github.com/mattpocock/skills). His `/grill-with-docs` and `/domain-modeling` grow the glossaries, and `node scripts/model.mjs` regenerates the map. `node scripts/ask.mjs` answers from it, a trace test holds it to the running app, and each module has its own PostgreSQL role.
7. **CI and health:** GitHub Actions runs `aspire do ci`, the project's health is measured against floors that only rise, with DORA adapted to a repository without deployment, and a check says whether the repository is ready to be public.
8. **Specifications and supply chain:** the behaviour of lists, items and their mail as Gherkin scenarios that run in `aspire do ci`, and a CycloneDX SBOM of every package with each licence checked against a policy.

## The site

`https://andonisan.github.io/bootstrap-2027/` is a dashboard of the last green build of `main`: the pipeline, the signals and their floors, delivery, the architecture, the events, the contracts, the decisions, the specifications and the SBOM, each rendered from the build's data, with the LikeC4 views and the event catalog embedded. The signals view shows the mode of every check (blocking, threshold or report), each signal's trend against its floor, and the share of commits co-written by an AI assistant next to the checks they all run. `node scripts/site.mjs` builds it locally into `_site/` after `aspire do ci`.

`AGENTS.md` says how to work in this repository, `ARCHITECTURE.md` what it aims for and where each fact about it lives, `DESIGN.md` how it looks, and `docs/decisions/` why it is the way it is.

## License

MIT, in `LICENSE`: use it, copy it and change it as you like. Copies keep the copyright notice.
