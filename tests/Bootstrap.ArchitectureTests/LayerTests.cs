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
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow($"{module}.Features")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Microsoft.EntityFrameworkCore")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Microsoft.AspNetCore");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Persistence_does_not_know_the_endpoints(string module)
    {
        var rule = Types().That().ResideInNamespaceOrBelow($"{module}.Persistence")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow($"{module}.Features");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Who_may_do_what_is_decided_at_the_endpoint_and_never_in_the_domain_or_the_persistence(string module)
    {
        var rule = Types().That().ResideInNamespaceOrBelow($"{module}.Domain")
            .Or().ResideInNamespaceOrBelow($"{module}.Persistence")
            .Should().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Bootstrap.BuildingBlocks.Authorization")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("Microsoft.AspNetCore.Authorization")
            .AndShould().NotDependOnAnyTypesThat().ResideInNamespaceOrBelow("System.Security.Claims");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void No_module_reads_the_signed_in_user_from_the_request(string module)
    {
        var rule = Types().That().ResideInNamespaceOrBelow(module)
            .Should().NotDependOnAnyTypesThat().HaveFullName("Microsoft.AspNetCore.Http.IHttpContextAccessor")
            .AndShould().NotDependOnAnyTypesThat().HaveFullName("System.Security.Claims.ClaimsPrincipal");

        Assert.True(rule.HasNoViolations(Architecture), Describe(rule));
    }

    private static string Describe(ArchUnitNET.Fluent.IArchRule rule) =>
        string.Join(Environment.NewLine, rule.Evaluate(Architecture).Where(result => !result.Passed).Select(result => result.Description));
}
