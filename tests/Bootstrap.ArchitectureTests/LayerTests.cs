using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace Bootstrap.ArchitectureTests;

public sealed class LayerTests
{
    private static readonly Architecture Architecture =
        new ArchLoader().LoadAssemblies([.. Modules.Assemblies]).Build();

    public static TheoryData<string> ModuleNames { get; } = new(Modules.Assemblies.Select(Modules.NameOf));

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void The_domain_depends_on_no_other_layer_and_no_framework(string module)
    {
        var rule = Types().That().ResideInNamespaceOrBelow($"{module}.Domain")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow($"{module}.Persistence")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow($"{module}.Endpoints")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Microsoft.EntityFrameworkCore")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Microsoft.AspNetCore");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Persistence_does_not_know_the_endpoints(string module)
    {
        var rule = Types().That().ResideInNamespaceOrBelow($"{module}.Persistence")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow($"{module}.Endpoints");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    private static string Describe(ArchUnitNET.Fluent.IArchRule rule) =>
        string.Join(Environment.NewLine, rule.Evaluate(Architecture).Where(result => !result.Passed).Select(result => result.Description));
}
