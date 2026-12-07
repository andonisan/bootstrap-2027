using System.Reflection;
using Bootstrap.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bootstrap.ArchitectureTests;

public sealed class AggregateConcurrencyTests
{
    private const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void Every_aggregate_root_that_can_change_is_saved_against_a_version()
    {
        var roots = Modules.Assemblies.SelectMany(AggregateRootsOf).Where(root => CanChange(root.Type)).ToArray();

        Assert.NotEmpty(roots);
        Assert.Empty(roots.Where(root => !root.Entity.GetProperties().Any(property => property.IsConcurrencyToken)).Select(root => root.Entity.Name));
    }

    [Fact]
    public void An_aggregate_root_written_once_has_no_door_to_change_it()
    {
        var written = Modules.Assemblies.SelectMany(AggregateRootsOf).Where(root => !CanChange(root.Type)).Select(root => root.Type.Name);

        Assert.Equal(["FlagChange", "Notification"], written.Order(StringComparer.Ordinal));
    }

    private static bool CanChange(Type root) =>
        root.GetMethods(Declared).Any(method => !method.IsPrivate && !method.IsSpecialName)
        || root.GetProperties(Declared).Any(property => property.SetMethod is { IsPrivate: false });

    private static IEnumerable<(IEntityType Entity, Type Type)> AggregateRootsOf(Assembly module) =>
        SnapshotOf(module).Model.GetEntityTypes()
            .Select(entity => (Entity: entity, Type: module.GetType(entity.Name)!))
            .Where(root => root.Type is not null && typeof(AggregateRoot).IsAssignableFrom(root.Type));

    private static ModelSnapshot SnapshotOf(Assembly module) =>
        (ModelSnapshot)Activator.CreateInstance(Assert.Single(module.GetTypes(), type => typeof(ModelSnapshot).IsAssignableFrom(type)), nonPublic: true)!;
}
