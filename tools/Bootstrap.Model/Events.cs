using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>The events, how domain events map to integration events, and the outbox table each mapping writes to.</summary>
internal sealed record EventFacts(
    IReadOnlyList<DomainEventFact> DomainEvents,
    IReadOnlyList<IntegrationEventFact> IntegrationEvents,
    IReadOnlyDictionary<string, string> IntegrationEventOf,
    IReadOnlyDictionary<string, string> Outboxes);

internal static class Events
{
    private const string OutboxMessage = "Bootstrap.BuildingBlocks.Messaging.OutboxMessage";

    public static EventFacts Read(ReadContext context)
    {
        var mappings = Mappings(context);
        var integrationEvents = context.ModuleTypes.Where(type => Extractor.Implements(type, Extractor.IntegrationEvent))
            .Select(type => new IntegrationEventFact(
                type.Name, type.ToDisplayString(), context.Repository.ModuleOf(type).OrFail($"the module of {type.Name}"), type.ContainingAssembly.Name, context.Repository.At(type), Docs.Summary(type),
                [.. mappings.Where(mapping => mapping.Value.Name == type.Name).Select(mapping => mapping.Key.Split('.')[^1]).Order(StringComparer.Ordinal)],
                Runtime.SchemaOf(type.ContainingAssembly.Name, $"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}")))
            .ToArray();
        var domainEvents = context.ModuleTypes.Where(type => Extractor.Implements(type, Extractor.DomainEvent))
            .Select(type => new DomainEventFact(
                type.Name, context.Repository.ModuleOf(type).OrFail($"the module of {type.Name}"), context.Repository.At(type), Docs.Summary(type), RaisersOf(context, type),
                mappings.GetValueOrDefault(type.ToDisplayString())))
            .ToArray();
        return new EventFacts(domainEvents, integrationEvents,
            mappings.ToDictionary(pair => pair.Key, pair => pair.Value.Name, StringComparer.Ordinal), Outboxes(context));
    }

    /// <summary>The methods whose body creates the domain event: <c>Raise(new ItemCompleted(...))</c>.</summary>
    private static CodeRef[] RaisersOf(ReadContext context, INamedTypeSymbol domainEvent) =>
        [.. context.Graph.Methods
            .Where(method => method.Facts.Creates.ContainsKey(domainEvent))
            .Select(method => new CodeRef(CallGraph.Name(method.Method), context.Repository.At(method.Method)))
            .OrderBy(raiser => raiser.Name, StringComparer.Ordinal)];

    /// <summary>The switch arms <c>DomainEvent e => new IntegrationEvent(...)</c>, by the domain event's full name.</summary>
    private static Dictionary<string, CodeRef> Mappings(ReadContext context)
    {
        var mappings = new Dictionary<string, CodeRef>(StringComparer.Ordinal);
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var arm in tree.GetRoot().DescendantNodes().OfType<SwitchExpressionArmSyntax>())
            {
                if (arm.Expression is not BaseObjectCreationExpressionSyntax creation
                    || model.GetTypeInfo(creation).Type is not { } integrationEvent || !Extractor.Implements(integrationEvent, Extractor.IntegrationEvent))
                {
                    continue;
                }
                if (PatternType(model, arm.Pattern) is { } domainEvent && Extractor.Implements(domainEvent, Extractor.DomainEvent))
                    mappings[domainEvent.ToDisplayString()] = new CodeRef(integrationEvent.Name, context.Repository.At(arm.GetLocation()));
            }
        }
        return mappings;
    }

    private static ITypeSymbol? PatternType(SemanticModel model, PatternSyntax pattern) => pattern switch
    {
        DeclarationPatternSyntax declaration => model.GetTypeInfo(declaration.Type).Type,
        TypePatternSyntax type => model.GetTypeInfo(type.Type).Type,
        RecursivePatternSyntax { Type: { } type } => model.GetTypeInfo(type).Type,
        _ => null,
    };

    /// <summary>Each module whose DbContext calls EnqueueIntegrationEvents in SaveChanges, with its outbox table.</summary>
    private static Dictionary<string, string> Outboxes(ReadContext context)
    {
        var outboxes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: "EnqueueIntegrationEvents" } enqueue
                    || model.GetEnclosingSymbol(invocation.SpanStart)?.ContainingType is not { } dbContext)
                {
                    continue;
                }
                var table = context.Tables.Of(dbContext.ToDisplayString(), OutboxMessage)
                    ?? throw new ExtractionException($"{dbContext.Name} calls {enqueue.Name} but maps no {OutboxMessage}");
                outboxes[context.Repository.ModuleOf(tree.FilePath).OrFail($"the module of {tree.FilePath}")] = table;
            }
        }
        return outboxes;
    }
}
