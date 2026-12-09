---
id: views-generated-from-the-code
title: "Architecture views are generated from the code"
decisions: [one-model-from-the-code, module-diagram-from-code, contracts-from-the-code, architecture-is-goals-and-pointers, public-site-on-pages]
rules: []
steps: [model, modules-diagram, api-build, test-functional, loop-test]
---

# Architecture views are generated from the code

## Essence

One model is extracted from the code with Roslyn, and each architecture view is generated from it: the event flow, the context map, the C4 views, the event catalog and the contracts. A view that differs from the code fails the build. Pages link the views and never copy them.

## The problem it solves here

A hand-drawn diagram goes stale the first time someone adds a project or a reference. The question a newcomer asks first, what happens when someone completes an item, crosses an endpoint, a domain event, the outbox table and a handler in another module. A generic code graph stops at the outbox. Here `node scripts/ask.mjs flow <event>` answers it from the model, each step with its file and line.

## Sketch

```text
tools/Bootstrap.Model (Roslyn) -> docs/model/model.json -> events.mmd, context-map.mmd, model.c4, docs/catalog/, docs/contracts/
```

The extractor is [`tools/Bootstrap.Model`](../../tools/Bootstrap.Model/), and the writer is [`model.mjs`](../../scripts/model.mjs). [`ARCHITECTURE.md`](../../ARCHITECTURE.md) says where each view is.

## The cost

The extractor knows this repository's conventions, and an event raised another way is missing from the model. A change to an endpoint, an event or a handler means running `node scripts/model.mjs` before the commit. A run takes about 8 seconds after the build.

## The signal that it is missing

Diagrams with a "last updated" date. An OpenAPI file edited by hand. Architecture questions answered by searching the code.

## When not to apply it

For a sketch of something that does not exist yet, draw it by hand. The model can only describe code that is there.

## What enforces it

- `model` extracts and generates into a temporary folder, validates with LikeC4 and the EventCatalog linter, and fails on any difference with the committed files.
- `modules-diagram` does the same for the project diagram, `docs/modules.mmd`.
- `api-build` builds the extractor and writes the OpenAPI document. `test-functional` holds the model to a real trace (`ModelTraceTests`). `loop-test` runs the views' and the site's tests.

## Where it comes from

Simon Brown, [the C4 model](https://c4model.com/). Gérald Barré, ["Generate OpenAPI specification at build time from the code in ASP.NET Core"](https://www.meziantou.net/generate-openapi-specification-at-build-time-from-the-code-in-asp-net-core.htm).

## Decision

[One model is extracted from the code](../decisions/2026-12-05-one-model-from-the-code.md), [the module diagram is generated from the code](../decisions/2026-12-05-module-diagram-from-code.md), [the contracts are generated from the code](../decisions/2026-12-05-contracts-from-the-code.md), [ARCHITECTURE.md lists the goals and points to every other source](../decisions/2026-12-09-architecture-is-goals-and-pointers.md), and [a public site on GitHub Pages](../decisions/2026-12-05-public-site-on-pages.md).
