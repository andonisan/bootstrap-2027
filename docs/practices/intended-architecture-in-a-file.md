---
id: intended-architecture-in-a-file
title: "The intended architecture is a reviewed file"
decisions: [intended-architecture-in-a-file]
rules: []
steps: [test-architecture]
---

# The intended architecture is a reviewed file

## Essence

The dependencies the architecture allows, between projects and between the layers of a module, are written in one file in the repository. A test compares the code with it and fails on any difference, so a new arrow has to appear in the diff of a pull request before it can merge.

## The problem it solves here

The rules were C# inside several tests. A dependency between two layers that the tests did not list went in unnoticed, and the next change took it as the way things are done. The generated diagrams showed it afterwards, as a fact. Here, if `Telemetry` in Todos starts using `Persistence`, `test-architecture` says `Telemetry depends on Persistence (... uses ...), which the layers of architecture.json do not allow`, and the fix is the code or a reviewed line in the file.

## Sketch

```json
"layers": {
  "Domain": [],
  "Persistence": ["Domain"],
  "Features": ["Domain", "Persistence", "Telemetry"]
}
```

The file is [`architecture.json`](../../architecture.json). The test is [`IntendedArchitectureTests.cs`](../../tests/Bootstrap.ArchitectureTests/IntendedArchitectureTests.cs).

## The cost

A real architecture change touches one more file, and removing a dependency means removing its line too, since an arrow nothing uses fails.

## The signal that it is missing

Layer rules that only exist in a wiki or a diagram. An architecture diagram generated from the code that nobody compares with what was meant. A review that finds a layer violation only after a second change has copied it.

## When not to apply it

In a codebase without layers or modules to keep apart, the file says nothing a reader can't see in the project list.

## What enforces it

- `IntendedArchitectureTests` in `test-architecture`: a dependency the file does not allow, a project or layer it does not name, a part it names that the code does not have, and an allowed dependency nothing uses. The comparison is tested on its own with made-up facts.

## Where it comes from

SonarQube's architecture verification, which keeps the intended architecture as a file in the repository ([Keep your Intended Architecture in your repository](https://community.sonarsource.com/t/keep-your-intended-architecture-in-your-repository/191991)). The check here is this repository's own, on ArchUnitNET, without a SonarQube server.

## Decision

[The intended architecture is a file, and the architecture tests compare the code with it](../decisions/2026-12-15-intended-architecture-in-a-file.md).
