---
id: modules-and-validation
title: "Modules: an explicit list, internal by default, two kinds of error"
status: superseded
date: 2026-12-05
supersedes: []
superseded-by: results-and-a-domain-without-primitives
enforced-by: [test-architecture, test-functional, test-unit]
scope: [src/Bootstrap.Server/Program.cs, "src/Modules/**", "src/Bootstrap.BuildingBlocks/Http/**", "src/Bootstrap.BuildingBlocks/Modules/**", "tests/Bootstrap.ArchitectureTests/**"]
modules: []
tags: [architecture, modules, validation]
---

# Modules: an explicit list, internal by default, two kinds of error

Superseded by [Result for expected failures, a domain without primitives, one door per aggregate](2026-12-06-results-and-a-domain-without-primitives.md): the domain returns a `Result` instead of throwing `DomainRuleException`, which is gone with its handler. The explicit list of modules, one project per module and the validation filter stay, and the new decision says so.

## Context

The first module, Todos, sets the pattern every later module copies. The earlier app discovered modules by reflection, split each module into several projects and validated requests with a third-party library.

## Decision

- The server lists its modules in `Program.cs` (`IModule[] modules = [new TodosModule()]`). One line is easier to read than a discovery convention, and the architecture tests read the server's references to know which modules exist.
- A module is one project whose only public type is its module class. Layers are folders (`Domain`, `Persistence`, `Endpoints`), and ArchUnitNET checks their direction. A `Contracts` project appears only when another module needs the module's events, in milestone 2.
- Request fields are validated with DataAnnotations through an endpoint filter (`ValidationFilter<T>`), with the length limits taken from the domain's constants. A failure returns a 400 ValidationProblem. Invariants live in the domain types and throw `DomainRuleException`, which becomes a 422 ProblemDetails whose `type` names the rule (`urn:bootstrap:rule:list.full`). No validation package.
- The server applies each module's migrations at startup and seeds in Development.

## Consequences

- Adding a module touches `Program.cs`, the solution and the expected list in the architecture tests. `ARCHITECTURE.md` lists the steps.
- Migrations at startup suit one instance. A deployment with several replicas will need a migration job first.
