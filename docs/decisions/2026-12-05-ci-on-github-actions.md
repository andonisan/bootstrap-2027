---
id: ci-on-github-actions
title: "CI on GitHub Actions: one job that runs aspire do ci"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: ci-in-two-stages
enforced-by: [loop-lint]
scope: [".github/workflows/ci.yml"]
modules: []
tags: [ci, security]
---

# CI on GitHub Actions: one job that runs aspire do ci

Superseded by [CI in two stages](2026-12-06-ci-in-two-stages.md): `ci.yml` has a commit job and an acceptance job instead of one job that runs `aspire do ci`, and each job has its own permissions and timeout. The rest stays, and the new decision says so.

## Context

Until now `aspire do ci` ran only on laptops, and "green before a merge" was a promise. The repository is hosted on GitHub, has no deployment and never will, so CI has one job: run the same checks on every pull request and on every push to `main`. A workflow is code that runs with a token, so it has to pass the same linters as the rest of the repository.

## Decision

- `.github/workflows/ci.yml` has one job on `ubuntu-24.04`: check out the whole history, install every tool of `mise.toml` with `jdx/mise-action`, install the packages and Chromium's system libraries, run `aspire do ci` with `CI` set, and upload the reports that `scripts/health.mjs` reads. The steps of `scripts/verify.mjs` stay the only definition of the checks. The workflow adds none.
- One job ran every step at first: `aspire do ci` already runs the steps in parallel along their dependencies, and the steps share the build, the coverage and the containers. Since 2026-12-06 there are two jobs, the commit stage and the acceptance stage, and the second builds again what it needs ([CI in two stages](2026-12-06-ci-in-two-stages.md)).
- The workflow pins its actions to commit SHAs, with the version in a comment, at versions at least a week old: `actions/checkout` v7.0.1, `jdx/mise-action` v5.3.0 (v5.4.0 was a week old to the hour), `actions/cache` v6.1.0, `actions/upload-artifact` v7.0.2. The mise binary is pinned too, 2026.11.14.
- The workflow has no permissions by default. The job gets `contents: read` for the checkout and `actions: read` so that the health step can read this workflow's runs on `main`, and the checkout drops its credentials after cloning. `GH_TOKEN` is set only on the step that runs `aspire do ci`.
- One run per ref at a time. A new push to a pull request cancels the run in progress; a push to `main` waits, so every commit on `main` gets its verdict. The job stops after 60 minutes.
- Caches: NuGet packages by the hash of the project and package files, the pnpm store and the Playwright browser by the lockfile, the tools by `mise-action`'s own key, the packages that `scripts/verify.mjs` runs through npx (`~/.npm/_npx`) by the hash of that script and the lockfile, and Trivy's database by the day. Trivy still downloads a new database once the cached one is past its `NextUpdate`, a day after it was built. StrykerJS's incremental file is not cached, so CI mutates everything, as `docs/decisions/2026-12-05-mutation-testing-in-ci.md` says.
- The database containers run one fixed tag, `src/Bootstrap.AppHost/PostgresImage.cs`: the AppHost pins it for `aspire start`, the chaos tests and the e2e tests, and `scripts/verify.mjs` reads it for the unit, functional and specification tests. When the AppHost used Aspire's default tag, a run downloaded a second image, and one that could change under it ([the move to PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md) moved the pin).
- The job starts by deleting toolchains of the runner image that nothing here uses: Android, GHC, CodeQL, PyPy, Go, Ruby, the image's own .NET and Swift, PowerShell, Chromium, the Azure CLI, Edge, Chrome, the JVMs, and every cached container image. The image leaves about 13 GB free, and the job needs about 12 GB more for the tools, the packages, the build, the containers and the scanners' databases. The first run, without this step, died when the disk filled up. After the step about 49 GB are free and the job peaks at about 37 GB used. The checks keep their parallel containers, and nothing in `scripts/verify.mjs` changed for disk. The step takes under a minute. A larger runner would avoid it, but it costs money and needs a repository setting.
- The `loop-lint` step runs actionlint and zizmor (pedantic) over every file in `.github/workflows/`, this one included.

## Consequences

- The whole job took about 18 minutes on `ubuntu-24.04` at first: about 1 to free the disk, 1 to install the tools and packages, and 15 for `aspire do ci` (5 on a laptop). With the mutation split in two, the npx and Trivy caches and one database image, it takes about 13: 9 for `aspire do ci` (4 on a laptop). Its longest path is now `install`, `web-test`, `mutation-web` (8 minutes, StrykerJS sharing the two cores with every other step) and `health`. `mutation-api` ends about 3 minutes earlier. The 60-minute limit leaves room. The second run on `main` passed every step with nothing else changed: the `mise install` of the `dotnet:` and `pipx:` tools, Chromium and Docker all worked on Linux the first time.
- The step that frees the disk depends on the paths of the runner image. When an image update moves a toolchain, `rm` does not delete anything and the job is back to about 13 GB free. Its `df` lines before and after show it.
- A pull request cannot merge on a SKIP: GitHub sets `CI`, and `docs/decisions/2026-12-05-skip-fails-in-ci.md` turns a SKIP into a failure.
- Making the check required on `main` is a repository setting, outside this repository's files.
- On `main`, two jobs after this one publish the documentation site to GitHub Pages: `docs/decisions/2026-12-05-public-site-on-pages.md`. The app itself is still never deployed.
