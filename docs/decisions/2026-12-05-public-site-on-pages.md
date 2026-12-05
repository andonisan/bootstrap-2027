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
  - `/`: a landing page that says what the repository is and how its health is kept: the steps of `aspire do ci` in groups, the floors of `health-baseline.json`, and DORA without deployment. Its numbers come from the build: the steps from `scripts/verify.mjs --list`, the floors from the baseline, the signals from `health.json`, and the commit. It takes the design tokens of `apps/web/src/app/styles/tokens.css` as they are, so it has the app's light and dark themes.
- The site is built on every push to `main`, after the `ci` job passed, from the health artifact of that same run. Nothing in `aspire do ci` changes: the site adds two jobs to `.github/workflows/ci.yml`.
  - `pages-build` has `contents: read` only. It installs node and pnpm of `mise.toml`, the packages, downloads the health artifact, runs the script and uploads the site with `actions/upload-pages-artifact`. It runs third-party code (EventCatalog and its dependencies), so it can't write to the repository or to Pages.
  - `pages-deploy` has `pages: write` and `id-token: write`, the `github-pages` environment and a `pages` concurrency group that never cancels a deployment in progress. It runs `actions/configure-pages`, which fails when Pages is not set to deploy from Actions, and `actions/deploy-pages`. It checks out nothing.
  - The actions are pinned to commit SHAs at versions at least a week old: `actions/download-artifact` v8.0.2, `actions/upload-pages-artifact` v5.0.0, `actions/configure-pages` v6.0.0, `actions/deploy-pages` v5.0.1. The jobs don't use a cache, which a pull request could have written.
- EventCatalog is `@eventcatalog/core` 5.19.1, published 2026-11-26. 5.21.1 was less than a week old. The script installs it into a temporary folder with `npm install --before=2026-11-28T00:00:00Z`. Its dependencies resolve as of that date on every build, and the repository and its scanners keep out a lockfile of about 800 packages. Its telemetry is off, and its link validation fails the build on a broken link or anchor.
- EventCatalog is licensed BUSL-1.1. Its Additional Use Grant allows production use without a fee to document a public open-source project, and personal use by an individual. This site is both. If the repository stops being public, the catalog leaves the site.
- The script fails when a file of the site contains the repository's local path, the home folder, the catalog's temporary folder or a name of `scripts/public-ready/config.json`.
- `scripts/site/site.test.mjs`, in the `loop-test` step, checks that every step of `scripts/verify.mjs` has a group on the landing page and every group entry is a step, that the decision links are rewritten, that the catalog's config fails on broken links, and that the landing page reads its numbers from its inputs. `loop-lint` runs actionlint and zizmor over the new jobs.

- The site also publishes the Gherkin report of the build at `/specs/` and the SBOM with its licence verdicts at `/sbom/`, copied from the `.verify/` folder of the same CI artifact. A build without them, such as one on a laptop, leaves both out and the landing page doesn't link them.

## Consequences

- The `health-and-dora-without-deployment` decision still holds: the site is documentation of the repository, not a deployment of the app, and DORA keeps counting merges to `main`.
- The site build takes about two minutes on a laptop, most of it EventCatalog's install and build. The site is about 45 MB: 38 for the catalog, 6.6 for the architecture views.
- `aspire do ci` does not build the site. A change to `docs/catalog/` that breaks EventCatalog shows on the next push to `main`, in the `pages-build` job, not in the pull request. Running `node scripts/site.mjs` after `aspire do ci` shows it before.
- `actions/upload-pages-artifact` leaves out hidden files, so EventCatalog's `catalog/.well-known/api-catalog` is not published. At `/catalog/.well-known/` it would not be at the site's well-known path anyway.
- Pages has to be set to deploy from GitHub Actions in the repository's settings, outside this repository's files.
- Moving to a newer EventCatalog is a change of the two values in `scripts/site.mjs`, the version and the resolution date, each at least a week old.
