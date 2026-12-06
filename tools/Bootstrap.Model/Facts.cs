using System.Text.Json.Nodes;

namespace Bootstrap.Model;

/// <summary>What the extractor reads from the code. scripts/model.mjs adds the decisions and writes docs/model/model.json.</summary>
internal sealed record CodeFacts(
    IReadOnlyList<ResourceFact> Resources,
    IReadOnlyList<ResourceReferenceFact> ResourceReferences,
    IReadOnlyList<ModuleFact> Modules,
    IReadOnlyList<RelationshipFact> Relationships,
    IReadOnlyList<EndpointFact> Endpoints,
    IReadOnlyList<DomainEventFact> DomainEvents,
    IReadOnlyList<IntegrationEventFact> IntegrationEvents,
    IReadOnlyList<HandlerFact> Handlers,
    IReadOnlyList<FeatureFlagFact> FeatureFlags);

/// <summary>A place in the code: a name and its <c>path:line</c>, relative to the repository.</summary>
internal sealed record CodeRef(string Name, string At);

/// <summary>A module, a bounded context: its project, its schema and tables, and its outbox or inbox table.</summary>
internal sealed record ModuleFact(
    string Name, string Project, string ModuleClass, string At, string? Summary, string? Contracts, string? Schema,
    IReadOnlyList<string> Tables, string? Outbox, string? Inbox);

/// <summary>A context-map relationship declared with [assembly: ContextRelationship] and the events it carries.</summary>
internal sealed record RelationshipFact(string Upstream, string Downstream, string Pattern, string PublishedLanguage, IReadOnlyList<string> Events, string At);

/// <summary>An HTTP endpoint, its route through its MapGroup chain, and what it reaches: domain methods, events, tables.</summary>
internal sealed record EndpointFact(
    string Module, string Method, string Route, string Handler, string At,
    IReadOnlyList<CodeRef> DomainMethods, IReadOnlyList<string> DomainEvents, IReadOnlyList<string> IntegrationEvents, IReadOnlyList<string> Writes,
    IReadOnlyList<string> Flags);

/// <summary>A feature flag of a module: its key, what it turns on, its owner, the day it has to be gone by, and the endpoints it hides while off.</summary>
internal sealed record FeatureFlagFact(string Key, string Module, string Kind, string Description, string Owner, string? RemoveBy, string At, IReadOnlyList<string> Endpoints);

/// <summary>A domain event, the methods that raise it, and the integration event it maps to, if any.</summary>
internal sealed record DomainEventFact(string Name, string Module, string At, string? Summary, IReadOnlyList<CodeRef> RaisedBy, CodeRef? MapsTo);

/// <summary>An integration event of a module's Contracts, with its JSON Schema as the outbox serializes it.</summary>
internal sealed record IntegrationEventFact(
    string Name, string FullName, string Owner, string Contracts, string At, string? Summary, IReadOnlyList<string> MappedFrom, JsonNode Schema);

/// <summary>A handler of an integration event, where it is registered, and the side effects it reaches.</summary>
internal sealed record HandlerFact(string Name, string Module, string Event, string At, string? Summary, IReadOnlyList<string> RegisteredAt, IReadOnlyList<EffectFact> Effects);

/// <summary>A side effect (<c>mail</c> or <c>write</c>), where it happens, and the calls from the handler to it.</summary>
internal sealed record EffectFact(string Kind, string Target, string At, IReadOnlyList<string> Path);

/// <summary>A resource of the AppHost: its name, its Aspire resource type, its parent resource and the path it runs.</summary>
internal sealed record ResourceFact(string Name, string Type, string? Parent, string? Path, string At);

/// <summary>A <c>WithReference</c>, <c>WaitFor</c> or <c>WithEnvironment</c> from one AppHost resource to another.</summary>
internal sealed record ResourceReferenceFact(string From, string To, string Kind, string At);
