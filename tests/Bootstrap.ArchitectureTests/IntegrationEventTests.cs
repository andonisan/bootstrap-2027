using System.Runtime.CompilerServices;
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using Bootstrap.BuildingBlocks.Messaging;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using Assembly = System.Reflection.Assembly;

namespace Bootstrap.ArchitectureTests;

/// <summary>Modules talk through events: a consumer sees the publisher's Contracts and nothing else of it.</summary>
public sealed class IntegrationEventTests
{
    private static readonly Assembly Todos = Assembly.Load("Bootstrap.Modules.Todos");
    private static readonly Assembly TodosContracts = Assembly.Load("Bootstrap.Modules.Todos.Contracts");
    private static readonly Assembly Notifications = Assembly.Load("Bootstrap.Modules.Notifications");

    private static readonly Architecture Architecture =
        new ArchLoader().LoadAssemblies(Todos, TodosContracts, Notifications).Build();

    private static string[] ModuleReferences(Assembly assembly) =>
        [.. assembly.GetReferencedAssemblies().Select(reference => reference.Name!).Where(name => name.StartsWith(Modules.Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    [Fact]
    public void Notifications_references_Todos_only_through_its_contracts()
    {
        Assert.Equal(["Bootstrap.Modules.Todos.Contracts"], ModuleReferences(Notifications));

        var rule = Types().That().ResideInAssembly(Notifications)
            .Should().NotDependOnAnyTypesThat().ResideInAssembly(Todos);
        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Fact]
    public void Todos_does_not_know_Notifications()
    {
        Assert.Equal(["Bootstrap.Modules.Todos.Contracts"], ModuleReferences(Todos));

        var rule = Types().That().ResideInAssembly(Todos)
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Bootstrap.Modules.Notifications");
        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Fact]
    public void Contracts_hold_only_immutable_integration_events_and_reference_no_module()
    {
        Assert.Contains(TodosContracts, Modules.Contracts);
        foreach (var contracts in Modules.Contracts)
        {
            Assert.Empty(ModuleReferences(contracts));
            foreach (var type in contracts.GetTypes().Where(type => !type.IsNested))
            {
                Assert.True(type.IsPublic && type.IsSealed && typeof(IIntegrationEvent).IsAssignableFrom(type), $"{type.FullName} is not a public sealed integration event");
                Assert.All(type.GetProperties(), property => Assert.True(IsInitOnly(property.SetMethod), $"{type.Name}.{property.Name} can be set after construction"));
            }
        }
    }

    private static bool IsInitOnly(System.Reflection.MethodInfo? setter) =>
        setter is null || setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    private static string Describe(ArchUnitNET.Fluent.IArchRule rule) =>
        string.Join(Environment.NewLine, rule.Evaluate(Architecture).Where(result => !result.Passed).Select(result => result.Description));
}
