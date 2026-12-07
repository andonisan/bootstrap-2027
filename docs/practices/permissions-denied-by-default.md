---
id: permissions-denied-by-default
title: "Permissions in code, denied by default"
decisions: [sign-in-through-a-bff]
rules: [CQS012]
steps: [api-build, test-analyzers, test-functional, test-architecture, specs]
---

# Permissions in code, denied by default

## Essence

A permission is declared in the module that owns it, with the roles that grant it. Each endpoint declares the permission it needs or that it allows anonymous callers. An endpoint that declares neither refuses everyone.

## The problem it solves here

Until sign-in, anyone who reached the API could do anything. Adding an endpoint and forgetting its authorization would open it. Here the fallback policy refuses an endpoint without a declaration, and a test reads the endpoint data source to find one. Keycloak carries roles only. The server translates them to permissions, so regranting one is a commit.

## Sketch

```csharp
public static readonly Permission ListsWrite = new("todos.lists.write", "Create lists, add items and change them.", Roles.Member, Roles.Admin);
endpoints.MapPost("/api/lists", ...).RequirePermission(TodosPermissions.ListsWrite);
```

The permissions of Todos are in [`TodosPermissions.cs`](../../src/Modules/Todos/Bootstrap.Modules.Todos/Features/TodosPermissions.cs), and the catalog in [`PermissionCatalog.cs`](../../src/Bootstrap.BuildingBlocks/Authorization/PermissionCatalog.cs).

## The cost

Each new endpoint needs a line, and each new permission a role that grants it. Lists are not per user yet: ownership is a domain rule for a later phase, and it is not a permission.

## The signal that it is missing

Role names checked inside handlers. `[Authorize]` sprinkled by hand, with no test that finds the endpoints that lack it.

## When not to apply it

Rules that depend on the data, such as "only the owner of this list", belong in the domain or the use case, with the data at hand. A permission is about the caller alone.

## What enforces it

- CQS012 fails `api-build` on a route mapped in a use case without `RequirePermission` or `AllowAnonymous` in its chain, or in the chain of its group. Its tests are in `UseCaseRulesTests`, in `test-analyzers`.
- `EndpointAuthorizationTests` in `test-functional`: each endpoint requires a registered permission or allows anonymous callers, and each permission is required by an endpoint.
- `LayerTests` in `test-architecture`: the domain and the persistence never see the user.
- `Session.feature` in `specs`: who may do what, in plain language.

## Where it comes from

Andrew Lock, ["Setting global authorization policies using the DefaultPolicy and the FallbackPolicy"](https://andrewlock.net/setting-global-authorization-policies-using-the-defaultpolicy-and-the-fallbackpolicy-in-aspnet-core-3/). Mukesh Murugan, ["Permission-based authorization in ASP.NET Core"](https://codewithmukesh.com/blog/permission-based-authorization-in-aspnet-core/).

## Decision

[Sign-in through a BFF: Keycloak, sessions on the server, permissions in code](../decisions/2026-12-06-sign-in-through-a-bff.md).
