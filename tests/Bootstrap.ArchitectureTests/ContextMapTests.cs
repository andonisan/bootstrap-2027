using System.Reflection;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using Bootstrap.BuildingBlocks.Modules;
using Microsoft.EntityFrameworkCore;
using Assembly = System.Reflection.Assembly;

namespace Bootstrap.ArchitectureTests;

/// <summary>
/// The context map that <see cref="ContextRelationshipAttribute"/> declares agrees with the code: every reference to
/// another module's Contracts is declared, every declaration has its reference, and a module that declares a translating
/// pattern uses the upstream's events only at its edge.
/// </summary>
public sealed class ContextMapTests
{
    private static readonly Architecture Architecture =
        new ArchLoader().LoadAssemblies([.. Modules.Assemblies, .. Modules.Contracts]).Build();

    public static TheoryData<string> ModuleNames { get; } = new(Modules.Assemblies.Select(Modules.NameOf));

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void A_module_declares_exactly_the_upstream_modules_whose_contracts_it_references(string module)
    {
        var assembly = Modules.Assemblies.Single(candidate => Modules.NameOf(candidate) == module);

        Assert.Empty(ContextMap.Contradictions(Declared(assembly), ReferencedUpstreams(assembly), ContractUsers(assembly)));
    }

    [Fact]
    public void Notifications_translates_the_events_of_Todos_at_its_edge()
    {
        var notifications = Modules.Assemblies.Single(module => Modules.NameOf(module) == "Bootstrap.Modules.Notifications");

        var declared = Assert.Single(Declared(notifications));
        Assert.Equal(("Todos", RelationshipPattern.AntiCorruptionLayer), (declared.Upstream, declared.Pattern));
        Assert.NotEmpty(ContractUsers(notifications));
    }

    [Fact]
    public void A_reference_without_a_declaration_is_a_contradiction()
    {
        var found = ContextMap.Contradictions([], ["Todos"], []);

        Assert.Equal(["references the Contracts of Todos without [assembly: ContextRelationship(\"Todos\", ...)]"], found);
    }

    [Fact]
    public void A_declaration_without_a_reference_is_a_contradiction()
    {
        var found = ContextMap.Contradictions([new ContextRelationshipAttribute("Todos", RelationshipPattern.Conformist)], [], []);

        Assert.Equal(["declares Todos upstream but references none of its Contracts"], found);
    }

    [Theory]
    [InlineData(RelationshipPattern.AntiCorruptionLayer)]
    [InlineData(RelationshipPattern.CustomerSupplier)]
    public void A_translating_module_that_uses_the_upstream_events_in_its_domain_is_a_contradiction(RelationshipPattern pattern)
    {
        var found = ContextMap.Contradictions(
            [new ContextRelationshipAttribute("Todos", pattern)], ["Todos"],
            [new ContractUser("Todos", "Bootstrap.Modules.Notifications.Domain.Notification", "Bootstrap.Modules.Notifications.Domain", IsModuleClass: false)]);

        Assert.Equal([$"is {pattern} towards Todos, yet Bootstrap.Modules.Notifications.Domain.Notification uses its Contracts outside Handlers/ and the module class"], found);
    }

    [Fact]
    public void A_conformist_module_may_use_the_upstream_events_anywhere()
    {
        var found = ContextMap.Contradictions(
            [new ContextRelationshipAttribute("Todos", RelationshipPattern.Conformist)], ["Todos"],
            [new ContractUser("Todos", "Bootstrap.Modules.Notifications.Domain.Notification", "Bootstrap.Modules.Notifications.Domain", IsModuleClass: false)]);

        Assert.Empty(found);
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void A_module_never_injects_another_modules_DbContext(string module)
    {
        var assembly = Modules.Assemblies.Single(candidate => Modules.NameOf(candidate) == module);
        var foreign = Modules.Assemblies.Where(other => other != assembly)
            .SelectMany(other => other.GetTypes().Where(type => typeof(DbContext).IsAssignableFrom(type)))
            .Select(type => type.FullName!)
            .ToHashSet(StringComparer.Ordinal);
        Assert.NotEmpty(foreign);

        var injected = assembly.GetTypes()
            .SelectMany(type => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(constructor => constructor.GetParameters())
                .Where(parameter => typeof(DbContext).IsAssignableFrom(parameter.ParameterType) && foreign.Contains(parameter.ParameterType.FullName!))
                .Select(parameter => $"{type.FullName} takes {parameter.ParameterType.FullName}"));
        var used = Architecture.Types.Where(type => type.Assembly.FullName.StartsWith(module + ",", StringComparison.Ordinal))
            .SelectMany(type => type.Dependencies.Where(dependency => foreign.Contains(dependency.Target.FullName))
                .Select(dependency => $"{type.FullName} uses {dependency.Target.FullName}"));

        Assert.Empty(injected.Concat(used));
    }

    private static ContextRelationshipAttribute[] Declared(Assembly module) =>
        [.. module.GetCustomAttributes<ContextRelationshipAttribute>()];

    private static string[] ReferencedUpstreams(Assembly module) =>
        [.. module.GetReferencedAssemblies().Select(reference => reference.Name!)
            .Where(name => name.StartsWith(Modules.Prefix, StringComparison.Ordinal) && Modules.IsContracts(name))
            .Select(ContextMap.ModuleOfContracts)
            .Where(upstream => upstream != Modules.NameOf(module)[Modules.Prefix.Length..])];

    /// <summary>The module's types that depend on a type of another module's Contracts, with the upstream it belongs to.</summary>
    private static ContractUser[] ContractUsers(Assembly module)
    {
        var name = Modules.NameOf(module);
        return [.. Architecture.Types
            .Where(type => type.Assembly.FullName.StartsWith(name + ",", StringComparison.Ordinal))
            .SelectMany(type => type.Dependencies
                .Select(dependency => dependency.Target.Assembly.FullName.Split(',')[0])
                .Where(target => Modules.IsContracts(target) && target.StartsWith(Modules.Prefix, StringComparison.Ordinal) && target != $"{name}.Contracts")
                .Distinct(StringComparer.Ordinal)
                .Select(target => new ContractUser(ContextMap.ModuleOfContracts(target), type.FullName, type.Namespace.FullName,
                    type.FullName.Split('+')[0] == $"{name}.{name[Modules.Prefix.Length..]}Module")))];
    }
}

/// <summary>A type of a module that uses another module's Contracts: the upstream, the type and its namespace.</summary>
public sealed record ContractUser(string Upstream, string Type, string Namespace, bool IsModuleClass);

/// <summary>The rules of the context map, apart from how the facts are read, so their tests can feed them made-up facts.</summary>
public static class ContextMap
{
    /// <summary><c>Bootstrap.Modules.Todos.Contracts</c> belongs to <c>Todos</c>.</summary>
    public static string ModuleOfContracts(string contractsAssembly) =>
        contractsAssembly[Modules.Prefix.Length..^".Contracts".Length];

    public static IReadOnlyList<string> Contradictions(
        IReadOnlyCollection<ContextRelationshipAttribute> declared, IReadOnlyCollection<string> referenced, IReadOnlyCollection<ContractUser> users)
    {
        var found = new List<string>();
        var upstreams = declared.Select(relationship => relationship.Upstream).ToHashSet(StringComparer.Ordinal);
        found.AddRange(referenced.Where(upstream => !upstreams.Contains(upstream)).Order(StringComparer.Ordinal)
            .Select(upstream => $"references the Contracts of {upstream} without [assembly: ContextRelationship(\"{upstream}\", ...)]"));
        found.AddRange(upstreams.Where(upstream => !referenced.Contains(upstream, StringComparer.Ordinal)).Order(StringComparer.Ordinal)
            .Select(upstream => $"declares {upstream} upstream but references none of its Contracts"));
        foreach (var relationship in declared.Where(relationship => relationship.Pattern != RelationshipPattern.Conformist))
        {
            found.AddRange(users
                .Where(user => user.Upstream == relationship.Upstream && !user.IsModuleClass
                    && !user.Namespace.EndsWith(".Handlers", StringComparison.Ordinal) && !user.Namespace.Contains(".Handlers.", StringComparison.Ordinal))
                .Select(user => user.Type).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
                .Select(type => $"is {relationship.Pattern} towards {relationship.Upstream}, yet {type} uses its Contracts outside Handlers/ and the module class"));
        }
        return found;
    }
}
