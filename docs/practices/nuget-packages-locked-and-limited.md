---
id: nuget-packages-locked-and-limited
title: "NuGet packages locked, mapped and limited"
decisions: [nuget-locked-and-mapped, bcl-cryptography-before-its-week, yamldotnet-before-its-week]
rules: []
steps: [api-restore, nuget, sbom]
---

# NuGet packages locked, mapped and limited

## Essence

A restore here, on a laptop or in CI, resolves the same packages, with the same hashes, from one feed, and a package that only provides an API gets only its compile and runtime assets, so it cannot run code in the build.

## The problem it solves here

Central package management pinned the direct packages, but the rest of the graph was resolved again on each restore, and a feed in a developer's global `nuget.config` could answer first. A package can also run MSBuild targets from its `build/` folder and code in the compiler from `analyzers/`. FluentValidation and Respawn have only a `lib/` folder today. A later version could add the others, and it would run in every build of this repository.

## Sketch

```xml
<BootstrapLibraryPackage Include="FluentValidation;Respawn;..." />
<PackageReference Update="@(BootstrapLibraryPackage)" IncludeAssets="compile;runtime" />
```

The lists are in [`Directory.Build.targets`](../../Directory.Build.targets), the feed in [`nuget.config`](../../nuget.config), and the restore in [`verify.mjs`](../../scripts/verify.mjs).

## The cost

A lock file per project, rewritten by `dotnet restore` after any package change and committed with it. Each new package needs a line that says whether it is a library or a build package.

## The signal that it is missing

No `packages.lock.json` in the repository. A restore that works on one machine and not on another. Nobody can say which packages run targets in the build.

## When not to apply it

A library that is itself published as a package should not pass its lock file to consumers. The lock file fixes this repository's own restores and nothing else.

## What enforces it

- `api-restore` restores with `--locked-mode`, so a lock file that does not match the projects fails.
- `nuget` runs `scripts/check-nuget.mjs`: cleared and mapped feeds, lock files on and committed, every package in one asset list. Its tests are in `scripts/nuget/`.
- `sbom` restores its copy of the tree with `--locked-mode` too. The SBOM lists the locked graph.

## Where it comes from

Gérald Barré, ["Limit what NuGet packages can do in your project"](https://www.meziantou.net/limit-what-nuget-packages-can-do-in-your-project.htm), and Microsoft's documentation of [lock files](https://learn.microsoft.com/nuget/consume-packages/package-references-in-project-files#locking-dependencies) and [package source mapping](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping).

## Decision

[NuGet packages: lock files, one mapped source, and the assets each package needs](../decisions/2026-12-06-nuget-locked-and-mapped.md). A package with a published vulnerability may enter before its week, as in [Microsoft.Bcl.Cryptography 11.0.1 enters before its week](../decisions/2026-12-11-bcl-cryptography-before-its-week.md) and [YamlDotNet 18.1.2 enters before its week](../decisions/2026-12-22-yamldotnet-before-its-week.md).
