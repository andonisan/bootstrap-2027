using System.Security.Claims;
using Bootstrap.BuildingBlocks.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class PermissionCatalogTests
{
    private static readonly Permission Read = new("todos.lists.read", "Read lists.", Roles.Member, Roles.Admin);
    private static readonly Permission Manage = new("flags.manage", "Manage flags.", Roles.Admin);

    public static TheoryData<string, Permission[]> Refused { get; } = new()
    {
        { "is not named area.thing.action", [new Permission("Todos.Read", "Bad name.", Roles.Member)] },
        { "is registered twice", [Read, new Permission(Read.Name, "Again.", Roles.Member)] },
        { "No role grants", [new Permission("todos.lists.read", "Nobody.")] },
        { "a role the server does not know", [new Permission("todos.lists.read", "Unknown role.", "owner")] },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public void A_catalog_that_cannot_be_trusted_is_refused_when_it_is_built(string reason, Permission[] permissions)
    {
        var refused = Assert.Throws<InvalidOperationException>(() => new PermissionCatalog(permissions));

        Assert.Contains(reason, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_signed_in_callers_roles_become_the_permissions_they_grant_in_order()
    {
        var catalog = new PermissionCatalog([Read, Manage]);

        Assert.Equal(["flags.manage", "todos.lists.read"], catalog.Of(User(Roles.Admin)));
        Assert.Equal(["todos.lists.read"], catalog.Of(User(Roles.Member)));
        Assert.Empty(catalog.Of(new ClaimsPrincipal(new ClaimsIdentity([new Claim(UserClaims.Role, Roles.Admin)]))));
        Assert.Equal("flags.manage", Manage.ToString());
    }

    [Fact]
    public async Task A_permission_policy_is_built_from_its_name_and_other_names_go_to_the_default_provider()
    {
        var options = Options.Create(new AuthorizationOptions { FallbackPolicy = PermissionPolicies.DenyByDefault });
        options.Value.AddPolicy("named", policy => policy.RequireAssertion(_ => true));
        var policies = new PermissionPolicies(options, new PermissionCatalog([Read]));

        var read = await policies.GetPolicyAsync(Read.Policy);

        Assert.Contains(read!.Requirements, requirement => requirement is PermissionRequirement { Permission: "todos.lists.read" });
        Assert.NotNull(await policies.GetPolicyAsync("named"));
        Assert.Same(PermissionPolicies.DenyByDefault, await policies.GetFallbackPolicyAsync());
        Assert.NotNull(await policies.GetDefaultPolicyAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => policies.GetPolicyAsync("permission:todos.lists.delete"));
    }

    private static ClaimsPrincipal User(string role) =>
        new(new ClaimsIdentity([new Claim(UserClaims.Id, "42"), new Claim(UserClaims.Role, role)], "Test", UserClaims.Name, UserClaims.Role));
}
