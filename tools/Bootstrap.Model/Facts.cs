using System.Text.Json.Nodes;

namespace Bootstrap.Model;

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

internal sealed record CodeRef(string Name, string At);

internal sealed record ModuleFact(
    string Name, string Project, string ModuleClass, string At, string? Summary, string? Contracts, string? Schema,
    IReadOnlyList<string> Tables, string? Outbox, string? Inbox);

internal sealed record RelationshipFact(string Upstream, string Downstream, string Pattern, string PublishedLanguage, IReadOnlyList<string> Events, string At);

internal sealed record EndpointFact(
    string Module, string Method, string Route, string Handler, string At,
    IReadOnlyList<CodeRef> DomainMethods, IReadOnlyList<string> DomainEvents, IReadOnlyList<string> IntegrationEvents, IReadOnlyList<string> Writes,
    IReadOnlyList<string> Flags);

internal sealed record FeatureFlagFact(string Key, string Module, string Kind, string Description, string Owner, string? RemoveBy, string At, IReadOnlyList<string> Endpoints);

internal sealed record DomainEventFact(string Name, string Module, string At, string? Summary, IReadOnlyList<CodeRef> RaisedBy, CodeRef? MapsTo);

internal sealed record IntegrationEventFact(
    string Name, string FullName, string Owner, string Contracts, string At, string? Summary, IReadOnlyList<string> MappedFrom, JsonNode Schema);

internal sealed record HandlerFact(string Name, string Module, string Event, string At, string? Summary, IReadOnlyList<string> RegisteredAt, IReadOnlyList<EffectFact> Effects);

internal sealed record EffectFact(string Kind, string Target, string At, IReadOnlyList<string> Path);

internal sealed record ResourceFact(string Name, string Type, string? Parent, string? Path, string At);

internal sealed record ResourceReferenceFact(string From, string To, string Kind, string At);
