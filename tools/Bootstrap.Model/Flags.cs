using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>
/// The feature flags of the modules: each <c>new FeatureFlag(...)</c> a field of a module holds, with its constant key,
/// description, owner, remove-by day (or <c>null</c>) and kind (release when left out), and the endpoints whose fluent
/// chain calls <c>RequireFlag</c> with it.
/// A <c>RequireFlag</c> anywhere else, or a flag the extractor cannot read as constants, stops the extraction.
/// </summary>
internal static class Flags
{
    private const string FeatureFlag = "Bootstrap.BuildingBlocks.Features.FeatureFlag";
    private const string Extensions = "Bootstrap.BuildingBlocks.Features.FeatureFlagExtensions";

    /// <summary>A flag as declared, by the field that holds it.</summary>
    internal sealed record Declaration(string Key, string Module, string Kind, string Description, string Owner, string? RemoveBy, string At);

    public static IReadOnlyDictionary<ISymbol, Declaration> Declarations(ReadContext context)
    {
        var declarations = new Dictionary<ISymbol, Declaration>(SymbolEqualityComparer.Default);
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var declarator in tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>())
            {
                if (declarator.Initializer?.Value is not BaseObjectCreationExpressionSyntax creation
                    || model.GetTypeInfo(creation).Type?.ToDisplayString() != FeatureFlag
                    || model.GetDeclaredSymbol(declarator) is not IFieldSymbol field)
                    continue;
                var arguments = creation.ArgumentList?.Arguments ?? default;
                if (arguments.Count is not (4 or 5))
                    throw new ExtractionException($"the flag at {context.Repository.At(field)} does not pass its key, description, owner, remove-by day and kind in order");
                var module = context.Repository.ModuleOf(tree.FilePath).OrFail($"the module of {tree.FilePath}");
                declarations[field] = new Declaration(
                    Text(model, arguments[0].Expression), module, arguments.Count == 5 ? Kind(model, arguments[4].Expression) : "Release",
                    Text(model, arguments[1].Expression), Text(model, arguments[2].Expression),
                    Day(model, arguments[3].Expression), context.Repository.At(field));
            }
        }
        var twice = declarations.Values.GroupBy(flag => flag.Key, StringComparer.Ordinal).FirstOrDefault(group => group.Skip(1).Any());
        return twice is null ? declarations : throw new ExtractionException($"the flag {twice.Key} is declared twice");
    }

    /// <summary>
    /// The endpoints with the keys of the flags they require: each RequireFlag call, followed down its receivers to the
    /// MapGet, MapPost or other Map call of the endpoint it guards. One that reaches no Map call is on a group, or
    /// elsewhere, and the model would not say which endpoints it hides: the extraction stops.
    /// </summary>
    public static IReadOnlyList<EndpointFact> Guard(ReadContext context, IReadOnlyDictionary<ISymbol, Declaration> flags, IReadOnlyList<EndpointFact> endpoints)
    {
        var keysAt = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var (model, tree) in context.ModuleTrees)
        {
            foreach (var call in tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Where(call => IsRequireFlag(model, call)))
            {
                var map = MapUnder(model, call) ?? throw new ExtractionException($"RequireFlag at {context.Repository.At(call)} is not on an endpoint's MapGet/MapPost/... chain");
                var at = context.Repository.At(map);
                if (!keysAt.TryGetValue(at, out var keys))
                    keysAt[at] = keys = new SortedSet<string>(StringComparer.Ordinal);
                keys.Add(KeyOf(model, call, flags));
            }
        }
        return [.. endpoints.Select(endpoint => keysAt.TryGetValue(endpoint.At, out var keys) ? endpoint with { Flags = [.. keys] } : endpoint)];
    }

    private static InvocationExpressionSyntax? MapUnder(SemanticModel model, InvocationExpressionSyntax call)
    {
        var receiver = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
        while (receiver is InvocationExpressionSyntax inner)
        {
            if (Endpoints.IsMap(model, inner))
                return inner;
            receiver = (inner.Expression as MemberAccessExpressionSyntax)?.Expression;
        }
        return null;
    }

    public static IReadOnlyList<FeatureFlagFact> Read(IReadOnlyDictionary<ISymbol, Declaration> flags, IReadOnlyList<EndpointFact> endpoints) =>
        [.. flags.Values.OrderBy(flag => flag.Key, StringComparer.Ordinal).Select(flag => new FeatureFlagFact(
            flag.Key, flag.Module, flag.Kind, flag.Description, flag.Owner, flag.RemoveBy, flag.At,
            [.. endpoints.Where(endpoint => endpoint.Flags.Contains(flag.Key, StringComparer.Ordinal)).Select(endpoint => $"{endpoint.Method} {endpoint.Route}")]))];

    private static bool IsRequireFlag(SemanticModel model, InvocationExpressionSyntax call) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { Name: "RequireFlag" } method
        && (method.ReducedFrom ?? method).ContainingType.ToDisplayString() == Extensions;

    private static string KeyOf(SemanticModel model, InvocationExpressionSyntax call, IReadOnlyDictionary<ISymbol, Declaration> flags)
    {
        var argument = call.ArgumentList.Arguments.FirstOrDefault()?.Expression;
        var symbol = argument is null ? null : model.GetSymbolInfo(argument).Symbol;
        return symbol is not null && flags.TryGetValue(symbol, out var flag)
            ? flag.Key
            : throw new ExtractionException($"RequireFlag({argument}) at {call.GetLocation().GetLineSpan()} does not name a flag field of a module");
    }

    private static string Text(SemanticModel model, ExpressionSyntax expression) =>
        model.GetConstantValue(expression) is { HasValue: true, Value: string text } ? text
            : throw new ExtractionException($"{expression} at {expression.GetLocation().GetLineSpan()} is not a constant string");

    private static string Kind(SemanticModel model, ExpressionSyntax expression) =>
        model.GetSymbolInfo(expression).Symbol is IFieldSymbol { ContainingType.Name: "FlagKind" } kind ? kind.Name
            : throw new ExtractionException($"{expression} at {expression.GetLocation().GetLineSpan()} is not a FlagKind member");

    private static string? Day(SemanticModel model, ExpressionSyntax expression)
    {
        if (model.GetConstantValue(expression) is { HasValue: true, Value: null })
            return null;
        var parts = expression is BaseObjectCreationExpressionSyntax { ArgumentList.Arguments: { Count: 3 } arguments }
            ? arguments.Select(argument => model.GetConstantValue(argument.Expression)).OfType<Optional<object?>>()
                .Where(part => part.HasValue).Select(part => part.Value).OfType<int>().ToArray()
            : [];
        return parts is [var year, var month, var day]
            ? new DateOnly(year, month, day).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : throw new ExtractionException($"{expression} at {expression.GetLocation().GetLineSpan()} is not new DateOnly(year, month, day) with constants");
    }
}
