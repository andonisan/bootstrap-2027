---
id: bcl-cryptography-before-its-week
title: "Microsoft.Bcl.Cryptography 11.0.1 enters before its week, for GHSA-jhxf-6qff-p2jg"
status: accepted
date: 2026-12-11
supersedes: []
superseded-by: null
enforced-by: [api-restore, nuget, trivy]
scope: [Directory.Packages.props, Directory.Build.targets, "**/packages.lock.json"]
modules: []
tags: [supply-chain, security]
---

# Microsoft.Bcl.Cryptography 11.0.1 enters before its week, for GHSA-jhxf-6qff-p2jg

## Context

Microsoft.Bcl.Cryptography reaches the server, the functional tests, the specs and `tools/Bootstrap.Model` through other packages, at 11.0.0. On 2026-12-10 the advisory [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) (CVE-2026-128145, high) named that version. NuGet's audit reports it as NU1903, which is an error here, so `api-restore` failed on every branch, `main` included, and every step after it stopped. `trivy` failed on the same package.

The fix is 11.0.1, published on 2026-12-08. Every dependency waits a week from its release before it enters (`minimumReleaseAge` in `pnpm-workspace.yaml`, and the same week for NuGet packages, as in [e2e-with-playwright-test](2026-12-05-e2e-with-playwright-test.md)). On 2026-12-11 the release was three days old.

## Decision

- **11.0.1 enters now, three days old.** Waiting until 2026-12-15 would leave every pipeline red for four days, and the version it replaces has a published vulnerability.
- **It is pinned in `Directory.Packages.props`.** With central transitive pinning, the packages that bring it get 11.0.1 instead of 11.0.0, and the lock files were written again with `dotnet restore`.
- **It is a library package** in `Directory.Build.targets`: on `net11.0` its `buildTransitive` folder contains only an empty placeholder file.

## Consequences

- From 2026-12-15 the version is a week old, and this pin is no longer an exception.
- When the packages that bring it reach 11.0.1 or later, the pin can go, after a restore shows the graph keeps that version.
- The next advisory on a package of the graph stops `api-restore` the same way. The way out is the same: pin the fixed version and write down why, if it is younger than a week.
