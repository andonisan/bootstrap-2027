using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>
/// The resources <c>aspire start</c> runs, read from <c>AppHost.cs</c>: each <c>Add*("name")</c> call, the resource it
/// hangs from (a database from its server), the path it runs, and the <c>WithReference</c>, <c>WaitFor</c> and
/// <c>WithEnvironment</c> calls between them. The opt-in resources added in other files are not part of it.
/// </summary>
internal static class AppHost
{
    private static readonly string[] Uses = ["WithReference", "WaitFor", "WithEnvironment"];

    public static (IReadOnlyList<ResourceFact> Resources, IReadOnlyList<ResourceReferenceFact> References) Read(Repository repository, Compilation compilation)
    {
        var tree = compilation.SyntaxTrees.SingleOrDefault(each => repository.Relative(each.FilePath) == "src/Bootstrap.AppHost/AppHost.cs")
            ?? throw new ExtractionException("src/Bootstrap.AppHost/AppHost.cs is not in the AppHost project");
        var model = compilation.GetSemanticModel(tree);
        var invocations = tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().ToArray();
        var resources = new List<ResourceFact>();
        var references = new List<ResourceReferenceFact>();
        foreach (var invocation in invocations)
        {
            if (Added(model, invocation) is { } added)
                resources.Add(Describe(repository, model, invocation, added));
            else if (Use(model, invocation) is { } use)
                references.Add(use with { At = repository.At(invocation) });
        }
        return ([.. resources.OrderBy(resource => resource.Name, StringComparer.Ordinal)],
            [.. references.DistinctBy(r => (r.From, r.To, r.Kind)).OrderBy(r => r.From, StringComparer.Ordinal).ThenBy(r => r.To, StringComparer.Ordinal).ThenBy(r => r.Kind, StringComparer.Ordinal)]);
    }

    private static ResourceFact Describe(Repository repository, SemanticModel model, InvocationExpressionSyntax invocation, (string Name, string Type) added)
    {
        var receiver = invocation.Expression is MemberAccessExpressionSyntax access ? ResourceOf(model, access.Expression) : null;
        var path = invocation.ArgumentList.Arguments.Skip(1).Select(argument => model.GetConstantValue(argument.Expression))
            .Where(constant => constant is { HasValue: true, Value: string })
            .Select(constant => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(invocation.SyntaxTree.FilePath).OrFail("the AppHost's folder"), ((string?)constant.Value).OrFail("a project path"))))
            .FirstOrDefault(full => File.Exists(full) || Directory.Exists(full));
        return new ResourceFact(added.Name, added.Type, receiver, path is null ? null : repository.Relative(path), repository.At(invocation));
    }

    /// <summary>The name and resource type of an <c>Add*("name")</c> call that returns a resource builder.</summary>
    private static (string Name, string Type)? Added(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { Name: var name } method || !name.StartsWith("Add", StringComparison.Ordinal))
            return null;
        if (method.ReturnType is not INamedTypeSymbol { Name: "IResourceBuilder", TypeArguments: [var resource] })
            return null;
        var first = invocation.ArgumentList.Arguments.FirstOrDefault();
        return first is not null && model.GetConstantValue(first.Expression) is { HasValue: true, Value: string resourceName }
            ? (resourceName, resource.Name)
            : null;
    }

    private static ResourceReferenceFact? Use(SemanticModel model, InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax access || !Uses.Contains(access.Name.Identifier.Text, StringComparer.Ordinal))
            return null;
        var from = ResourceOf(model, access.Expression);
        var to = invocation.ArgumentList.Arguments.Select(argument => ResourceOf(model, argument.Expression)).FirstOrDefault(name => name is not null);
        return from is null || to is null || from == to ? null : new ResourceReferenceFact(from, to, access.Name.Identifier.Text, string.Empty);
    }

    /// <summary>The resource an expression stands for: through fluent calls, locals and <c>GetEndpoint</c>.</summary>
    private static string? ResourceOf(SemanticModel model, ExpressionSyntax expression)
    {
        switch (expression)
        {
            case InvocationExpressionSyntax invocation when Added(model, invocation) is { } added:
                return added.Name;
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax access }:
                return ResourceOf(model, access.Expression);
            case IdentifierNameSyntax name when model.GetSymbolInfo(name).Symbol is ILocalSymbol local
                && local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: var value }:
                return ResourceOf(model, value);
            default:
                return null;
        }
    }
}
