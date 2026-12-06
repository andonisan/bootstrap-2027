using Microsoft.CodeAnalysis;

namespace Bootstrap.Model;

/// <summary>Loads the solution and reads each kind of fact from it, sorted so that the same code gives the same file.</summary>
internal static class Extractor
{
    public const string IntegrationEvent = "Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent";
    public const string DomainEvent = "Bootstrap.BuildingBlocks.Domain.IDomainEvent";

    public static async Task<CodeFacts> ExtractAsync(Repository repository, CancellationToken cancellationToken)
    {
        var compilations = await Solution.LoadAsync(repository, cancellationToken);
        var modules = compilations.Where(compilation => compilation.SyntaxTrees.Any(tree => repository.ModuleOf(tree.FilePath) is not null)).ToArray();
        var tables = new Tables(modules.ToDictionary(compilation => compilation.AssemblyName.OrFail("an assembly name"), compilation => Runtime.TablesOf(compilation.AssemblyName.OrFail("an assembly name")), StringComparer.Ordinal));
        var graph = CallGraph.Build(compilations, tables);
        var context = new ReadContext(repository, compilations, graph, tables);

        var events = Events.Read(context);
        var handlers = Handlers.Read(context);
        var flags = Flags.Declarations(context);
        var endpoints = Flags.Guard(context, flags, Endpoints.Read(context, events));
        var appHost = AppHost.Read(repository, compilations.Single(compilation => compilation.AssemblyName == "Bootstrap.AppHost"));
        return new CodeFacts(
            appHost.Resources,
            appHost.References,
            Modules.Read(context, events.Outboxes),
            Modules.Relationships(context, handlers),
            endpoints,
            events.DomainEvents,
            events.IntegrationEvents,
            handlers,
            Flags.Read(flags, endpoints));
    }

    public static bool Implements(ITypeSymbol type, string contract) =>
        type.TypeKind != TypeKind.Interface && type.AllInterfaces.Any(each => each.OriginalDefinition.ToDisplayString() == contract);
}

/// <summary>What every reader needs: the repository, the compilations, the call graph and the tables.</summary>
internal sealed record ReadContext(Repository Repository, IReadOnlyList<Compilation> Compilations, CallGraph Graph, Tables Tables)
{
    /// <summary>The types declared in a module's projects (its Contracts included), in a stable order.</summary>
    public IEnumerable<INamedTypeSymbol> ModuleTypes => Graph.Types
        .Where(type => Repository.ModuleOf(type) is not null)
        .OrderBy(type => type.ToDisplayString(), StringComparer.Ordinal);

    public IEnumerable<(SemanticModel Model, SyntaxTree Tree)> ModuleTrees => Compilations
        .SelectMany(compilation => compilation.SyntaxTrees.Where(tree => Repository.ModuleOf(tree.FilePath) is not null)
            .Select(tree => (compilation.GetSemanticModel(tree), tree)))
        .OrderBy(pair => pair.Item2.FilePath, StringComparer.Ordinal);
}
