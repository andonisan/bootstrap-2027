# The module diagram is generated from the code

- **Status:** Accepted
- **Date:** 2026-12-05

## Context

A hand-drawn architecture diagram goes stale the first time someone adds a project or a reference. The diagram has to come from the same files the build reads.

## Decision

- `scripts/modules-diagram.mjs` reads the projects under `src/`, grouped by module, their `ProjectReference` items and the resources in `src/Bootstrap.AppHost/AppHost.cs`, and writes a Mermaid flowchart to `docs/modules.mmd` and to the generated block in `ARCHITECTURE.md`.
- The `modules-diagram` step runs it with `--check` and fails when either copy differs from what the code gives. The fix is to run the script and commit the result.

## Consequences

- The diagram shows projects, references and AppHost resources. A relation that the code does not declare, such as an event between modules, appears only when it becomes code.
- Mermaid renders on GitHub, so the copy in `ARCHITECTURE.md` doesn't need an image.
