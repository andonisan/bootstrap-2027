using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bootstrap.Model;

/// <summary>
/// The facts only the built assemblies give: an integration event's JSON Schema, from the outbox's own serializer
/// options, and the tables each DbContext maps, from the model EF Core builds for its design-time factory.
/// </summary>
internal static class Runtime
{
    private static readonly JsonSchemaExporterOptions SchemaOptions = new() { TreatNullObliviousAsNonNullable = true };

    public static JsonNode SchemaOf(string assembly, string fullName)
    {
        var type = Assembly.Load(assembly).GetType(fullName, throwOnError: true).OrFail(fullName);
        var schema = IntegrationEventName.Json.GetJsonSchemaAsNode(type, SchemaOptions);
        schema["title"] = type.Name;
        return schema;
    }

    /// <summary>Every (DbContext, entity) of an assembly, by full type names, mapped to its <c>schema.Table</c>.</summary>
    public static IReadOnlyDictionary<(string Context, string Entity), string> TablesOf(string assembly)
    {
        var tables = new Dictionary<(string, string), string>();
        foreach (var factory in Assembly.Load(assembly).GetTypes().Where(IsDesignTimeFactory))
        {
            using var context = Create(factory);
            foreach (var entity in context.Model.GetEntityTypes().Where(entity => entity.GetTableName() is not null))
                tables[(context.GetType().FullName.OrFail("a DbContext's name"), entity.ClrType.FullName.OrFail("an entity's name"))] = $"{entity.GetSchema()}.{entity.GetTableName()}";
        }
        return tables;
    }

    private static bool IsDesignTimeFactory(Type type) => !type.IsAbstract && type.GetInterfaces()
        .Any(contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IDesignTimeDbContextFactory<>));

    private static DbContext Create(Type factory)
    {
        var contract = factory.GetInterfaces().First(each => each.IsGenericType && each.GetGenericTypeDefinition() == typeof(IDesignTimeDbContextFactory<>));
        var instance = Activator.CreateInstance(factory, nonPublic: true).OrFail(factory.Name);
        return (DbContext)contract.GetMethod(nameof(IDesignTimeDbContextFactory<>.CreateDbContext)).OrFail("CreateDbContext").Invoke(instance, [Array.Empty<string>()]).OrFail($"a DbContext from {factory.Name}");
    }
}
