using Microsoft.CodeAnalysis;

namespace Bootstrap.Model;

/// <summary>The modules (one bounded context each) and the context-map relationships their assemblies declare.</summary>
internal static class Modules
{
    private const string Module = "Bootstrap.BuildingBlocks.Modules.IModule";
    private const string Relationship = "Bootstrap.BuildingBlocks.Modules.ContextRelationshipAttribute";
    private const string Inbox = "Bootstrap.BuildingBlocks.Messaging.InboxMessage";

    public static IReadOnlyList<ModuleFact> Read(ReadContext context, IReadOnlyDictionary<string, string> outboxes)
    {
        var modules = new List<ModuleFact>();
        foreach (var type in context.ModuleTypes.Where(type => Extractor.Implements(type, Module)))
        {
            var name = context.Repository.ModuleOf(type).OrFail($"the module of {type.Name}");
            var contracts = context.Compilations.FirstOrDefault(compilation => compilation.AssemblyName == $"{type.ContainingAssembly.Name}.Contracts");
            var dbContext = context.Graph.Types.FirstOrDefault(each => SymbolEqualityComparer.Default.Equals(each.ContainingAssembly, type.ContainingAssembly)
                && each.BaseType?.ToDisplayString() == "Microsoft.EntityFrameworkCore.DbContext");
            var schema = dbContext?.GetMembers("Schema").OfType<IFieldSymbol>().FirstOrDefault()?.ConstantValue as string;
            var tables = dbContext is null ? [] : context.Tables.All.Where(each => each.Context == dbContext.ToDisplayString()).ToArray();
            var project = Path.GetDirectoryName(type.Locations.First(location => location.IsInSource).SourceTree?.FilePath).OrFail($"the project of {type.Name}");
            modules.Add(new ModuleFact(
                name, context.Repository.Relative(project), type.Name, context.Repository.At(type), Docs.Summary(type), contracts?.AssemblyName, schema,
                [.. tables.Select(each => each.Table).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)],
                outboxes.GetValueOrDefault(name),
                tables.Where(each => each.Entity == Inbox).Select(each => each.Table).FirstOrDefault()));
        }
        return [.. modules.OrderBy(module => module.Name, StringComparer.Ordinal)];
    }

    /// <summary>Each <c>[assembly: ContextRelationship(upstream, pattern)]</c>, with the upstream's events the downstream handles.</summary>
    public static IReadOnlyList<RelationshipFact> Relationships(ReadContext context, IReadOnlyList<HandlerFact> handlers)
    {
        var relationships = new List<RelationshipFact>();
        foreach (var compilation in context.Compilations)
        {
            foreach (var attribute in compilation.Assembly.GetAttributes().Where(each => each.AttributeClass?.ToDisplayString() == Relationship))
            {
                var upstream = ((string?)attribute.ConstructorArguments[0].Value).OrFail("the upstream of a ContextRelationship");
                var pattern = attribute.ConstructorArguments[1];
                var patternName = pattern.Type.OrFail("the pattern of a ContextRelationship").GetMembers().OfType<IFieldSymbol>().First(field => Equals(field.ConstantValue, pattern.Value)).Name;
                var location = attribute.ApplicationSyntaxReference.OrFail("the source of a ContextRelationship").GetSyntax().GetLocation();
                var downstream = context.Repository.ModuleOf(location.SourceTree?.FilePath).OrFail("the module that declares a ContextRelationship");
                var events = context.ModuleTypes
                    .Where(type => context.Repository.ModuleOf(type) == upstream && Extractor.Implements(type, Extractor.IntegrationEvent))
                    .Select(type => type.Name)
                    .Where(name => handlers.Any(handler => handler.Module == downstream && handler.Event == name));
                relationships.Add(new RelationshipFact(upstream, downstream, patternName, $"Bootstrap.Modules.{upstream}.Contracts",
                    [.. events.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)], context.Repository.At(location)));
            }
        }
        return [.. relationships.OrderBy(r => r.Upstream, StringComparer.Ordinal).ThenBy(r => r.Downstream, StringComparer.Ordinal)];
    }
}
