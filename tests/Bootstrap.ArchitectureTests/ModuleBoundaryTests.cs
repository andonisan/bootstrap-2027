using System.Reflection;
using Bootstrap.BuildingBlocks.Modules;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.ArchitectureTests;

public sealed class ModuleBoundaryTests
{
    [Fact]
    public void The_server_hosts_the_expected_modules()
    {
        Assert.Equal(["Bootstrap.Modules.Flags", "Bootstrap.Modules.Notifications", "Bootstrap.Modules.Todos"], Modules.Assemblies.Select(Modules.NameOf).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void No_module_references_another_module()
    {
        var crossings = Modules.Assemblies
            .SelectMany(module => module.GetReferencedAssemblies()
                .Where(reference => reference.Name!.StartsWith(Modules.Prefix, StringComparison.Ordinal)
                    && !Modules.IsContracts(reference.Name))
                .Select(reference => $"{Modules.NameOf(module)} -> {reference.Name}"))
            .ToArray();

        Assert.Empty(crossings);
    }

    [Fact]
    public void No_module_references_a_composition_root()
    {
        string[] roots = ["Bootstrap.Server", "Bootstrap.AppHost"];
        var crossings = Modules.Assemblies
            .SelectMany(module => module.GetReferencedAssemblies()
                .Where(reference => roots.Contains(reference.Name, StringComparer.Ordinal))
                .Select(reference => $"{Modules.NameOf(module)} -> {reference.Name}"))
            .ToArray();

        Assert.Empty(crossings);
    }

    [Fact]
    public void A_module_exports_nothing_but_its_module_class_and_its_generated_migrations()
    {
        foreach (var module in Modules.Assemblies)
        {
            var exported = module.GetExportedTypes()
                .Where(type => type.Namespace?.EndsWith(".Persistence.Migrations", StringComparison.Ordinal) != true)
                .ToArray();

            var only = Assert.Single(exported);
            Assert.True(typeof(IModule).IsAssignableFrom(only), $"{Modules.NameOf(module)} exports {only.FullName}");
            Assert.EndsWith("Module", only.Name, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Every_module_keeps_its_tables_in_a_schema_named_after_it()
    {
        foreach (var module in Modules.Assemblies)
        {
            var moduleName = Modules.NameOf(module)[Modules.Prefix.Length..];
            var contexts = module.GetTypes().Where(type => typeof(DbContext).IsAssignableFrom(type) && !type.IsAbstract).ToArray();

            var context = Assert.Single(contexts);
            var schema = context.GetField("Schema", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue();
            Assert.Equal(moduleName.ToLowerInvariant(), schema);
        }
    }
}
