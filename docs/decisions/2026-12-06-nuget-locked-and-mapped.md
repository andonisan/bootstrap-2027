---
id: nuget-locked-and-mapped
title: "NuGet packages: lock files, one mapped source, and the assets each package needs"
status: accepted
date: 2026-12-06
supersedes: []
superseded-by: null
enforced-by: [api-restore, nuget, sbom]
scope: [nuget.config, Directory.Build.props, Directory.Build.targets, Directory.Packages.props, "**/packages.lock.json", scripts/check-nuget.mjs]
modules: []
tags: [supply-chain, security, ci]
---

# NuGet packages: lock files, one mapped source, and the assets each package needs

## Context

Central package management pins the version of every direct package, and transitive pinning lifts the transitive ones it names, but nothing pinned the rest of the graph: a restore on another day, or on a machine with another feed in its global `nuget.config`, could resolve a different package with the same name. A package is also more than a DLL. Its `build/` and `buildTransitive/` folders hold MSBuild targets that run in every build, and its `analyzers/` folder holds code that runs in the compiler. Gérald Barré lists what a project can do about it in ["Limit what NuGet packages can do in your project"](https://www.meziantou.net/limit-what-nuget-packages-can-do-in-your-project.htm): `IncludeAssets`, `ExcludeAssets` and `PrivateAssets` on each reference, with lock files and package source mapping.

## Decision

- **Lock files.** `Directory.Build.props` sets `RestorePackagesWithLockFile`, and each of the 19 projects commits its `packages.lock.json`, with the content hash of every package in its graph. The `api-restore` step restores with `--locked-mode`, on a laptop and in CI, so a lock file that does not match the projects fails the step instead of being rewritten. The `sbom` step restores its copy of the tree the same way. The lock files don't list a runtime-specific package, so one set serves macOS and Linux. After changing a package, `dotnet restore` rewrites them, and they go in the same commit.
- **One source, mapped.** `nuget.config` clears the feeds a machine may have and adds nuget.org, and `packageSourceMapping` maps every package (`*`) to it. When a package matches no mapping, NuGet fails the restore.
- **Only the assets each package needs.** `Directory.Build.targets` sorts every package of `Directory.Packages.props` into two lists. A library (`BootstrapLibraryPackage`: FluentValidation, Respawn, Npgsql, OpenTelemetry and 16 more) is something the code calls, and its references get `IncludeAssets="compile;runtime"`: a later version cannot add build targets or analyzers that would run here. None of the 20 has such assets today, so nothing changed in the build. A build package (`BootstrapBuildPackage`) is one whose build, analyzer or generator assets the build uses: the Aspire hosting packages, the test frameworks and coverlet, Reqnroll, `Microsoft.AspNetCore.OpenApi` (a source generator), `Microsoft.AspNetCore.Mvc.Testing` (its targets copy the deps file the tests need), `Microsoft.Extensions.ApiDescription.Server` (it writes the OpenAPI document), EF Core Design (already `PrivateAssets="all"`), `Microsoft.Extensions.Http.Resilience` and `Aspire.Npgsql.EntityFrameworkCore.PostgreSQL` (their `buildTransitive` targets), and the Roslyn packages of the analyzers and the model extractor. The global analyzers keep the assets `GlobalPackageReference` gives them, analyzers and build only, never a runtime dependency.
- **The `nuget` step** runs `scripts/check-nuget.mjs`: `nuget.config` clears and maps, lock files are switched on, every project has a committed lock file, and every package is in exactly one of the two lists. So a new package needs a decision about its assets in the commit that adds it. Its tests are in `scripts/nuget/`, run by `loop-test`.

## Consequences

- The lock files add about 19 files and a few thousand lines of JSON that change only with a package.
- `--locked-mode` makes forgetting `dotnet restore` after a package change a red build rather than a silent drift.
- The asset lists are kept by hand. A library that later needs its build assets fails the build or its tests, and moves to the other list with the reason in the commit.
- Signed-package verification (`trustedSigners`) is not set: nuget.org signs every package with its repository certificate, and requiring author signatures would refuse packages signed with that one alone. It can be added later in `nuget.config`.
