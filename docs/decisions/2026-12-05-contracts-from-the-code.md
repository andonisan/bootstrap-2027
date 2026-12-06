---
id: contracts-from-the-code
title: "The OpenAPI and AsyncAPI contracts are generated from the code and checked"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [model, api-build, loop-test]
scope: ["docs/contracts/**", scripts/model.mjs, "scripts/model/**", "src/Bootstrap.Server/**", "src/Modules/Todos/Bootstrap.Modules.Todos/Features/**", "scripts/site/**", scripts/site.mjs]
modules: [Todos, Notifications]
tags: [architecture, docs, messaging, api]
---

# The OpenAPI and AsyncAPI contracts are generated from the code and checked

## Context

The model of the code (see [one model from the code](2026-12-05-one-model-from-the-code.md)) answers what an endpoint or an event sets off. A client of the HTTP API, or the author of a new handler, asks a different question: what does it send, and what does it get back? The standard answers are an OpenAPI document for the HTTP API and an AsyncAPI document for the events. EventCatalog shows both on a service's page and in its schema explorer. A contract written by hand drifts from the code on the first change nobody remembers to copy.

## Decision

- **ASP.NET Core writes the OpenAPI document.** `Microsoft.Extensions.ApiDescription.Server` 11.0.0 runs on a Release build of `src/Bootstrap.Server` and writes `obj/openapi/Bootstrap.Server.json`, in OpenAPI 3.1 because the validator and EventCatalog read 3.1 and the 3.2 default of .NET 11 is newer than both. The build runs the entry point under `GetDocument.Insider`. `Program.cs` sees that, gives the modules connection strings that are never opened, and skips the migrations and the seed. Each endpoint has a name, a summary, the module's tag, and the status codes the code returns or declares: 400 behind a validation filter, 404 for a missing list or item, and 422 where a domain rule refuses the request. The document is not served at runtime outside Development, as before.
- **`scripts/model.mjs` writes the AsyncAPI 3.0 document from the model.** One channel per integration event, whose address is the type name the outbox stores. One `send` operation for the publishing module, and one `receive` operation per module that handles it, whose description lists each handler with its file and line. Each message's payload is the JSON Schema the catalog already shows, and the document doesn't declare a server, because there is no broker. Its description says that the transport is the outbox table and the dispatcher in the same process.
- **Both are committed in `docs/contracts/`, and the `model` step checks them.** `node scripts/model.mjs --check` copies the built OpenAPI document and writes the AsyncAPI one into a temporary folder, validates them, and fails when they differ from the committed files. `@apidevtools/swagger-parser` 13.1.0 validates the OpenAPI document. The AsyncAPI one is validated against the JSON Schema of `@asyncapi/specs` 6.11.1 with `ajv` 8.20.0 and `ajv-formats` 3.0.1. All of them run offline. `@asyncapi/parser` would add Spectral, about 130 packages and a telemetry package, for rules this document doesn't need.
- **EventCatalog shows them the native way.** Each service lists its contracts under `specifications`: the OpenAPI document for a module with endpoints, the AsyncAPI one for a module that sends or handles events. `scripts/model/catalog.mjs` copies each file next to the service's page.
- **The dashboard has a Contracts view.** `scripts/site.mjs` copies both files to `contracts/` on the site. The view lists the endpoints by tag with their status codes, and each event with the modules that send and receive it and the fields of its payload, read from the two documents.

## Consequences

- A change to an endpoint's route, parameters, responses or summary, or to an event, changes `docs/contracts/`, and `node scripts/model.mjs` has to run before the commit, as for the model.
- `--no-build` reads the OpenAPI document the last Release build wrote. A Debug build writes none. The build for `aspire start` takes as long as before.
- A response the code returns without declaring it, such as a 500 from an unhandled exception, is missing from the OpenAPI document.
- The contracts are at version 1.0.0, like the catalog. A change shows in the diff, not in a version number.
- Each use case nests a type named `Request`. `ApiContract` names its schema after the use case (`CreateListRequest`) and writes the paths in route order. Renaming a use case, or mapping the use cases in another order, leaves the contract as it is.
