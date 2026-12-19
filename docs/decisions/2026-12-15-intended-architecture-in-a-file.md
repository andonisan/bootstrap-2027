---
id: intended-architecture-in-a-file
title: "The intended architecture is a file, and the architecture tests compare the code with it"
status: accepted
date: 2026-12-15
supersedes: []
superseded-by: null
enforced-by: [test-architecture]
scope: [architecture.json, tests/Bootstrap.ArchitectureTests/IntendedArchitectureTests.cs, tests/Bootstrap.ArchitectureTests/Bootstrap.ArchitectureTests.csproj]
modules: [Todos, Notifications, Flags]
tags: [architecture, modules]
---

# The intended architecture is a file, and the architecture tests compare the code with it

## Context

The architecture tests already refused a module that references another module, and a domain that uses its persistence. Each of those rules was a line of C# inside a test, so the architecture they allowed was spread over several files and read only by someone who opened them. When a `Telemetry` namespace started using `Persistence`, say, the tests had to name that pair for the review to hear of it. Once merged, the next change copied it.

`docs/modules.mmd` and `docs/model/` draw the dependencies, but they are generated from the code: they say what is, never what was meant. SonarQube verifies an intended architecture on each analysis, kept in a file in the repository. That needs a SonarQube server or SonarQube Cloud. The Sonar analyzer the build runs (`sonar.globalconfig`) has no architecture rule.

## Decision

- **`architecture.json`, at the root, is the intended architecture.** `projects` lists, for each project the server loads, the projects it may reference. `layers` lists, for each top namespace of a module (`Domain`, `Persistence`, `Features`, `Handlers`, `Mail`, `Telemetry`), the other layers of the same module it may use. The module class, in the module's root namespace, composes the layers and may use all of them. The file changes only in a pull request, where a new arrow is a line of the diff that a reviewer sees.
- **`IntendedArchitectureTests` holds the code to the file, both ways.** It reads the references of every `Bootstrap.*` assembly from `Bootstrap.Server` down, and, with ArchUnitNET, the type dependencies between the layers of each module. It fails on a dependency the file does not allow, on a project or a layer the file does not name, on a part of the file the code does not have, and on an allowed dependency nothing uses. With that last case, an arrow left behind in the file fails at once, before the next change can use it unseen.
- **The comparison is a pure function** (`IntendedArchitecture.Contradictions`), tested with made-up facts for each way the code and the file can disagree, apart from the two tests that read the real assemblies.
- **No SonarQube server.** The test runs in `test-architecture`, in the commit stage, on a laptop as in CI. ArchUnitNET was already a dependency.

## Consequences

- A new layer, a new project or a new reference between them changes `architecture.json` in the same pull request, or `test-architecture` fails.
- `LayerTests` keeps the rules that are about frameworks and types (EF Core and ASP.NET Core stay out of the domain, and claims are read at the endpoint). Two of its rules overlap with the file (the domain depends on nothing else in its module, and persistence stays away from the features); they stay as tests by name, so the change check does not count them lost.
- The test reads the compiled assemblies, where the compiler has already copied each constant into the code that reads it. The use cases take their span tags from `TodosTelemetry.ListIdTag` and the like, and that leaves `Features` without a dependency on `Telemetry` in the file: the first run in CI failed until that arrow came out.
- The web keeps its layers in Steiger (`web-fsd`), which reads Feature-Sliced Design's own layer order. This file is about the API.
- A Roslyn analyzer reading the same file would fail in the compiler and in the editor. It is left for later: it costs an analyzer per rule and its tests, and the test already fails before merge.
