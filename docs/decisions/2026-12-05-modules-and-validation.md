# How a module is built: an explicit list, internal by default, two kinds of error

- **Status:** Accepted
- **Date:** 2026-12-05

## Context

The first module, Todos, sets the pattern every later module copies. The earlier app discovered modules by reflection, split each module into several projects and validated requests with a third-party library.

## Decision

- The server lists its modules in `Program.cs` (`IModule[] modules = [new TodosModule()]`). Reading one line is simpler than knowing a discovery convention; the architecture tests read the server's references to know which modules exist.
- A module is one project whose only public type is its module class. Layers are folders (`Domain`, `Persistence`, `Endpoints`), and ArchUnitNET checks their direction. A `Contracts` project appears only when another module needs the module's events, in milestone 2.
- Request shape is validated with DataAnnotations through an endpoint filter (`ValidationFilter<T>`), with the length limits taken from the domain's constants: a failure is a 400 ValidationProblem. Invariants live in the domain types and throw `DomainRuleException`, which becomes a 422 ProblemDetails whose `type` names the rule (`urn:bootstrap:rule:list.full`). No validation package.
- The server applies each module's migrations at startup and seeds in Development.

## Consequences

- Adding a module touches `Program.cs`, the solution and the expected list in the architecture tests; `ARCHITECTURE.md` lists the steps.
- Migrations at startup suit one instance; a deployment with several replicas will need a migration job first.
