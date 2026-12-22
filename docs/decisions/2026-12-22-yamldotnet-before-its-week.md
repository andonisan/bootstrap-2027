---
id: yamldotnet-before-its-week
title: "YamlDotNet 18.1.2 enters before its week, for GHSA-r5w3-c3gf-w53h"
status: accepted
date: 2026-12-22
supersedes: []
superseded-by: null
enforced-by: [api-restore, nuget, trivy]
scope: [Directory.Packages.props, Directory.Build.targets, "**/packages.lock.json"]
modules: []
tags: [supply-chain, security]
---

# YamlDotNet 18.1.2 enters before its week, for GHSA-r5w3-c3gf-w53h

## Context

YamlDotNet reaches the AppHost, the chaos tests and the end-to-end host through `Aspire.Hosting`, at 18.1.0. The advisory [GHSA-r5w3-c3gf-w53h](https://github.com/advisories/GHSA-r5w3-c3gf-w53h) (high) names 18.1.0 and 18.1.1. NuGet's audit reports it as NU1903, which is an error here, so `api-restore` fails on every branch, `main` included, and every step after it stops.

The fix is 18.1.2, published on 2026-12-20. Every dependency waits a week from its release before it enters, so on 2026-12-22 the release is two days too young.

## Decision

- **18.1.2 enters now, two days old**, as [Microsoft.Bcl.Cryptography did](2026-12-11-bcl-cryptography-before-its-week.md): waiting until 2026-12-27 leaves every pipeline red for five days, and the version it replaces has a published vulnerability.
- **It is pinned in `Directory.Packages.props`.** With central transitive pinning, `Aspire.Hosting` gets 18.1.2 instead of 18.1.0, and the lock files are written again with `dotnet restore`.
- **It is a library package** in `Directory.Build.targets`: its package holds only `lib` assemblies, with no build or analyzer assets.

## Consequences

- From 2026-12-27 the version is a week old, and this pin is no longer an exception.
- When `Aspire.Hosting` brings 18.1.2 or later, the pin can go, after a restore shows the graph keeps that version.
