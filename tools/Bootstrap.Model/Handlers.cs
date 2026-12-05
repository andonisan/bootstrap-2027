using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>The integration event handlers: what each handles, where it is registered, and the side effects it reaches.</summary>
internal static class Handlers
{
    private const string Handler = "Bootstrap.BuildingBlocks.Messaging.IIntegrationEventHandler<TEvent>";

    public static IReadOnlyList<HandlerFact> Read(ReadContext context)
    {
        var registrations = Registrations(context);
        var handlers = new List<HandlerFact>();
        foreach (var type in context.ModuleTypes.Where(type => Extractor.Implements(type, Handler)))
        {
            foreach (var contract in type.AllInterfaces.Where(each => each.OriginalDefinition.ToDisplayString() == Handler))
            {
                var handled = contract.TypeArguments[0];
                var method = type.FindImplementationForInterfaceMember(contract.GetMembers("HandleAsync").Single()) as IMethodSymbol
                    ?? throw new ExtractionException($"{type.Name} implements {contract} without HandleAsync");
                handlers.Add(new HandlerFact(
                    type.Name, context.Repository.ModuleOf(type).OrFail($"the module of {type.Name}"), handled.Name, context.Repository.At(method), Docs.Summary(type),
                    [.. registrations.Where(r => r.Event == handled.ToDisplayString() && r.Handler == type.ToDisplayString()).Select(r => r.At).Order(StringComparer.Ordinal)],
                    EffectsOf(context, method)));
            }
        }
        return [.. handlers.OrderBy(handler => handler.Event, StringComparer.Ordinal).ThenBy(handler => handler.Name, StringComparer.Ordinal)];
    }

    /// <summary>Every mail and table write reachable from a method, each once, at the nearest place that does it, with the chain of calls to it.</summary>
    public static IReadOnlyList<EffectFact> EffectsOf(ReadContext context, IMethodSymbol method)
    {
        var effects = new List<EffectFact>();
        foreach (var (reached, path) in context.Graph.Reach(method))
        {
            foreach (var sink in context.Graph.FactsOf(reached)?.Sinks ?? [])
            {
                if (!effects.Exists(effect => effect.Kind == sink.Kind && effect.Target == sink.Target))
                    effects.Add(new EffectFact(sink.Kind, sink.Target, context.Repository.At(sink.At), [.. path.Select(CallGraph.Name)]));
            }
        }
        return [.. effects.OrderBy(effect => effect.Kind, StringComparer.Ordinal).ThenBy(effect => effect.Target, StringComparer.Ordinal)];
    }

    /// <summary>The <c>AddIntegrationEventHandler&lt;TEvent, THandler&gt;()</c> calls in the modules.</summary>
    private static List<(string Event, string Handler, string At)> Registrations(ReadContext context)
    {
        var found = new List<(string, string, string)>();
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var invocation in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "AddIntegrationEventHandler", TypeArguments.Length: 2 } add)
                    found.Add((add.TypeArguments[0].ToDisplayString(), add.TypeArguments[1].ToDisplayString(), context.Repository.At(invocation)));
            }
        }
        return found;
    }
}
