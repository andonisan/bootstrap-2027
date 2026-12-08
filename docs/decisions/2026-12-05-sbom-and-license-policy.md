---
id: sbom-and-license-policy
title: "A CycloneDX SBOM from Trivy, and every licence checked against a policy"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [sbom, loop-test]
scope: [license-policy.json, scripts/check-licenses.mjs, scripts/verify.mjs]
modules: []
tags: [security, supply-chain]
---

# A CycloneDX SBOM from Trivy, and every licence checked against a policy

## Context

The `trivy` step looks for known vulnerabilities, but nothing listed what the repository is made of, nor under which licences. A list of components (an SBOM) answers "are we affected?" when a new advisory comes out, and the licences show whether a package may be used at all. A copyleft licence in a dependency can oblige the app to be published under it.

## Decision

- Trivy, already pinned for the `trivy` step, writes the SBOM in CycloneDX (`trivy fs --format cyclonedx --scanners license --include-dev-deps`). No new tool: the CycloneDX .NET tool and cdxgen were the alternatives, each one more thing to pin.
- Trivy reads NuGet licences from `packages.lock.json` and the `.nuspec` files in the NuGet cache, and npm licences from `node_modules`. The `sbom` step restores a copy of the tracked files against the committed lock files (`--locked-mode`) and installs its packages, and Trivy reads that copy. The working tree is never changed.
- The SBOM lists the packages of every project the repository restores, tests and tools included, and the npm dev dependencies. A build tool is never part of the app, but it runs on every laptop and in CI. The exceptions say which packages stay out of the app.
- `scripts/check-licenses.mjs` reads the SBOM and applies `license-policy.json`. Allowed: MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC, 0BSD, Zlib, Unlicense, CC0-1.0, BlueOak-1.0.0, PSF-2.0 and PostgreSQL (Npgsql's, added with [PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md)), which ask for no more than a notice, and MPL-2.0, whose copyleft covers only the files of the package itself, which nobody here changes. Everything else fails. GPL and AGPL would bind the app. LGPL's terms for relinking are a decision per package. Source-available and proprietary licences fail too, and so does a package whose licence the SBOM doesn't know.
- An exception names packages by purl, with a reason. It either gives the licence a person read in a package whose metadata Trivy can't read (a licence file, an optional binary for another platform), or accepts a licence outside the list for that package alone (`"accept": true`). An exception without a reason, one that matches no package, or one that says a licence other than the SBOM's, fails the check. Trivy's own licence severities can't do that: a package with no licence would be left out silently, and its ignore file works by file path, not by package.
- The step writes `.verify/sbom/sbom.cdx.json` and a summary, `.verify/sbom/licenses.json`. CI keeps both as an artifact. Without the Trivy CLI it runs Trivy's pinned image, with the NuGet cache mounted read-only.

## Consequences

- The first run had 776 packages, all permissive or MPL-2.0 but six, which are exceptions now: two native Microsoft packages of the first database client (Microsoft's licence terms, gone with [PostgreSQL](2026-12-06-postgresql-instead-of-sql-server.md)), Microsoft.NETCore.Platforms (from the analyzers), caniuse-lite (CC-BY-4.0, data), prexit (WTFPL) and SonarAnalyzer.CSharp.
- SonarAnalyzer.CSharp has been under the SONAR Source-Available License since 10.x. It runs only inside the compiler, but it is not open source, and `AGENTS.md` asks for public open-source packages only. Replacing it is a separate decision.
- A licence change in a package update fails `sbom` until the policy or the exception says why it is fine.
- Optional npm binaries are installed only for the machine that runs the step. The exceptions for the other platforms give the licence of the package they belong to, and on a platform where Trivy reads it, the two must match.
- The site publishes the SBOM at `/sbom/` ([the public site](2026-12-05-public-site-on-pages.md)).
