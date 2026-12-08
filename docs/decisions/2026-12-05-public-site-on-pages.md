---
id: public-site-on-pages
title: "A public site on GitHub Pages: the health board, the architecture views and the event catalog"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [loop-lint, loop-test]
scope: [scripts/site.mjs, "scripts/site/**", ".github/workflows/ci.yml"]
modules: []
tags: [ci, docs]
---

# A public site on GitHub Pages: the health board, the architecture views and the event catalog

## Context

The repository is public, and it is the example of a project whose health is kept as code. The views that show it are generated and never committed: `docs/health/` is written by `scripts/health.mjs` in CI and kept only as an artifact for 30 days, the LikeC4 views need `likec4 serve` or a build, and the event catalog in `docs/catalog/` is a set of `.mdx` files that need EventCatalog to become pages. Someone reading the repository on GitHub sees none of them.

## Decision

- `scripts/site.mjs` builds a static site in `_site/` (ignored by git), served at `https://andonisan.github.io/bootstrap-2027/`, from four parts:
  - `/health/`: the board and `health.json` that `scripts/health.mjs` wrote, copied as they are.
  - `/architecture/`: `likec4 build docs/architecture`, with the site's base path.
  - `/catalog/`: an EventCatalog static build of a copy of `docs/catalog/`. In the copy, the links to the decisions (relative repository paths such as `../../../decisions/<file>.md`) point at the file on GitHub. The generated sources stay as `scripts/model.mjs` writes them.
  - `/`: a dashboard, one page with a sidebar of views (`NAV` in `scripts/site/dashboard.mjs`): overview, pipeline, signals, delivery, architecture, events, contracts, flags, decisions, practices, specifications and SBOM. It started as a landing page that linked the other parts, and each part had its own look and its own navigation. The dashboard replaced it for three reasons. A reader finds everything in one place. Every view wears one design system, the tokens of `apps/web/src/app/styles/tokens.css` taken as they are, with the app's light and dark themes. And each view is rendered from the data where the data is this repository's, and embedded where the tool is someone else's.
    - Rendered from the data: the steps from `scripts/verify.mjs --list`, the signals, the modes and the step durations from `health.json`, the trends from `history.json`, the floors from `health-baseline.json`, the resources, modules and events from `docs/model/model.json`, the decisions from the frontmatter of `docs/decisions/`, the scenarios from the `.feature` files of `tests/Bootstrap.Specs/Features`, and the packages and licences from the SBOM, its licence summary and `license-policy.json`.
    - Embedded: the LikeC4 views and the event catalog, each in a frame under the view that lists the same model, with a link to its own path. A frame loads when its view opens for the first time.
    - The generator writes all the HTML and escapes every value. The page's script shows one view for the address's fragment, loads a frame, filters rows and switches the theme. It never builds markup. Without JavaScript every view shows one after another and the two embeds are links. The page loads nothing from another host.
    - The other paths stay as they were, so a link to `/health/`, `/architecture/`, `/catalog/`, `/specs/` or `/sbom/sbom.cdx.json` still works.
- The site is built on every push to `main`, after the `acceptance` job passed, from the health artifact of that same run. Nothing in `aspire do ci` changes: the site adds two jobs to `.github/workflows/ci.yml`.
  - `pages-build` has `contents: read` only. It installs node and pnpm of `mise.toml`, the packages, downloads the health artifact, runs the script and uploads the site with `actions/upload-pages-artifact`. It runs third-party code (EventCatalog and its dependencies), so it can't write to the repository or to Pages.
  - `pages-deploy` has `pages: write` and `id-token: write`, the `github-pages` environment and a `pages` concurrency group that never cancels a deployment in progress. It runs `actions/configure-pages`, which fails when Pages is not set to deploy from Actions, and `actions/deploy-pages`. It checks out nothing.
  - The actions are pinned to commit SHAs at versions at least a week old: `actions/download-artifact` v8.0.2, `actions/upload-pages-artifact` v5.0.0, `actions/configure-pages` v6.0.0, `actions/deploy-pages` v5.0.1. The jobs don't use a cache, which a pull request could have written.
- EventCatalog is `@eventcatalog/core` 5.19.1, published 2026-11-26. 5.21.1 was less than a week old. The script installs it into a temporary folder with `npm install --before=2026-11-28T00:00:00Z`. Its dependencies resolve as of that date on every build, and the repository and its scanners keep out a lockfile of about 800 packages. Its telemetry is off, and its link validation fails the build on a broken link or anchor.
- EventCatalog is licensed BUSL-1.1. Its Additional Use Grant allows production use without a fee to document a public open-source project, and personal use by an individual. This site is both. If the repository stops being public, the catalog leaves the site.
- The script fails when a file of the site contains the repository's local path, the home folder, the catalog's temporary folder or a name of `scripts/public-ready/config.json`.
- `scripts/site/site.test.mjs`, in the `loop-test` step, checks that every step of `scripts/verify.mjs` has a group on the dashboard and every group entry is a step, that the decision links are rewritten, that the catalog's config fails on broken links, that the dashboard reads its numbers from its inputs and escapes them, that it loads nothing from another host, that a missing report shows as missing, and that the reader of the `.feature` files reads the ones in the repository. `loop-lint` runs actionlint and zizmor over the new jobs.

- The site also publishes the Gherkin report of the build at `/specs/` and the SBOM with its licence verdicts at `/sbom/`, copied from the `.verify/` folder of the same CI artifact. A build without them, such as one on a laptop that has not run `aspire do ci`, leaves both out. The SBOM view then says the build has none and how to produce it, and the specifications view still lists the scenarios, without the link to the run report.

## Consequences

- The `health-and-dora-without-deployment` decision still holds: the site is documentation of the repository, not a deployment of the app, and DORA keeps counting merges to `main`.
- The site build takes about two minutes on a laptop, most of it EventCatalog's install and build. The site is about 45 MB: 38 for the catalog, 6.6 for the architecture views.
- `aspire do ci` does not build the site. A change to `docs/catalog/` that breaks EventCatalog shows on the next push to `main`, in the `pages-build` job, not in the pull request. Running `node scripts/site.mjs` after `aspire do ci` shows it before.
- `actions/upload-pages-artifact` leaves out hidden files, so EventCatalog's `catalog/.well-known/api-catalog` is not published. At `/catalog/.well-known/` it would not be at the site's well-known path anyway.
- Pages has to be set to deploy from GitHub Actions in the repository's settings, outside this repository's files.
- The dashboard is one HTML file of about 230 KB, most of it the table of packages. It is plain HTML, CSS and one script, written by hand in `scripts/site/`, so a new view is a function and its test.
- A step of `scripts/verify.mjs` without a group in `scripts/site/dashboard.mjs` fails the site's tests and its build.
- The catalog's config has a fixed `cId`, so every build is the same catalog.
- Moving to a newer EventCatalog is a change of the two values in `scripts/site.mjs`, the version and the resolution date, each at least a week old.
