using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>
/// The minimal-API endpoints of the modules: <c>MapGet</c>, <c>MapPost</c> and the rest, with the route prefixed by the
/// <c>MapGroup</c> calls it hangs from, and what its handler reaches through the call graph.
/// </summary>
internal static class Endpoints
{
    private static readonly string[] Verbs = ["MapGet", "MapPost", "MapPut", "MapPatch", "MapDelete"];

    public static IReadOnlyList<EndpointFact> Read(ReadContext context, EventFacts events)
    {
        var endpoints = new List<EndpointFact>();
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (IsMap(model, invocation, out var verb, out var receiver))
                    endpoints.Add(Read(context, events, model, invocation, (verb, receiver)));
            }
        }
        return [.. endpoints.OrderBy(endpoint => endpoint.Route, StringComparer.Ordinal).ThenBy(endpoint => endpoint.Method, StringComparer.Ordinal)];
    }

    public static bool IsMap(SemanticModel model, InvocationExpressionSyntax invocation) => IsMap(model, invocation, out _, out _);

    private static bool IsMap(SemanticModel model, InvocationExpressionSyntax invocation, out string verb, out ExpressionSyntax receiver)
    {
        verb = string.Empty;
        receiver = invocation.Expression;
        if (invocation.Expression is not MemberAccessExpressionSyntax access || !Verbs.Contains(access.Name.Identifier.Text, StringComparer.Ordinal))
            return false;
        if (model.GetSymbolInfo(invocation) is not { Symbol: IMethodSymbol { ContainingType.Name: "EndpointRouteBuilderExtensions" } } || invocation.ArgumentList.Arguments.Count < 2)
            return false;
        verb = access.Name.Identifier.Text[3..].ToUpperInvariant();
        receiver = access.Expression;
        return true;
    }

    private static EndpointFact Read(ReadContext context, EventFacts events, SemanticModel model, InvocationExpressionSyntax map, (string Verb, ExpressionSyntax Receiver) target)
    {
        var arguments = map.ArgumentList.Arguments;
        var route = Route(Prefix(model, target.Receiver) + Constant(model, arguments[0].Expression));
        var root = context.Graph.Root(model, arguments[1].Expression);
        var reached = context.Graph.Reach(root).Select(pair => pair.Method).ToArray();
        var domainEvents = reached
            .SelectMany(method => context.Graph.FactsOf(method)?.Creates.Keys ?? Enumerable.Empty<INamedTypeSymbol>())
            .Where(type => Extractor.Implements(type, Extractor.DomainEvent))
            .Select(type => type.ToDisplayString()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var module = context.Repository.ModuleOf(map.SyntaxTree.FilePath).OrFail($"the module of {map.SyntaxTree.FilePath}");
        var integrationEvents = domainEvents.Where(events.IntegrationEventOf.ContainsKey).Select(name => events.IntegrationEventOf[name])
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        var writes = Handlers.EffectsOf(context, root).Where(effect => effect.Kind == "write").Select(effect => effect.Target);
        if (integrationEvents.Length > 0)
            writes = writes.Append(events.Outboxes.GetValueOrDefault(module) ?? throw new ExtractionException($"{module} raises integration events but has no outbox"));
        return new EndpointFact(
            module, target.Verb, route, CallGraph.Name(root), context.Repository.At(map),
            [.. reached.Where(method => IsDomain(method) && context.Repository.ModuleOf(method) == module).Select(method => new CodeRef(CallGraph.Name(method), context.Repository.At(method))).OrderBy(r => r.Name, StringComparer.Ordinal)],
            [.. domainEvents.Select(name => name.Split('.')[^1])],
            integrationEvents,
            [.. writes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
            []);
    }

    private static bool IsDomain(IMethodSymbol method) =>
        method.MethodKind != MethodKind.AnonymousFunction && method.ContainingNamespace.ToDisplayString().EndsWith(".Domain", StringComparison.Ordinal);

    /// <summary>The route prefix of a builder: the MapGroup calls it was made from, through locals and fluent calls.</summary>
    private static string Prefix(SemanticModel model, ExpressionSyntax builder)
    {
        switch (builder)
        {
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "MapGroup" } access } group:
                return Prefix(model, access.Expression) + Constant(model, group.ArgumentList.Arguments[0].Expression);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax fluent }:
                return Prefix(model, fluent.Expression);
            case IdentifierNameSyntax name when model.GetSymbolInfo(name).Symbol is ILocalSymbol local
                && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: var value }:
                return Prefix(model, value);
            default:
                return string.Empty;
        }
    }

    /// <summary><c>/api/lists</c> and <c>/</c> make <c>/api/lists</c>, as ASP.NET Core joins them.</summary>
    private static string Route(string joined)
    {
        var route = joined.Replace("//", "/", StringComparison.Ordinal);
        return route.Length > 1 ? route.TrimEnd('/') : route;
    }

    private static string Constant(SemanticModel model, ExpressionSyntax expression) =>
        model.GetConstantValue(expression) is { HasValue: true, Value: string text } ? text
            : throw new ExtractionException($"the route {expression} at {expression.GetLocation().GetLineSpan()} is not a constant");
}
