using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// The rules of authorization, on the server's own endpoints: each one says who may call it, and the one that says
/// nothing lets nobody in. A rule written in a decision and not here would be a wish.
/// </summary>
public sealed class EndpointAuthorizationTests(ApiFixture api)
{
    private IEnumerable<RouteEndpoint> Endpoints => api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

    [Fact]
    public void Every_endpoint_requires_a_registered_permission_or_says_it_allows_anonymous_callers()
    {
        var catalog = api.Services.GetRequiredService<PermissionCatalog>();

        var silent = Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Where(endpoint => endpoint.Metadata.GetOrderedMetadata<Permission>() is not [var permission] || !catalog.Contains(permission.Name)
                || !endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => data.Policy == permission.Policy))
            .Select(endpoint => endpoint.DisplayName);

        Assert.Empty(silent);
    }

    [Fact]
    public void Every_permission_is_required_by_some_endpoint()
    {
        var required = Endpoints.SelectMany(endpoint => endpoint.Metadata.GetOrderedMetadata<Permission>()).Select(permission => permission.Name).ToHashSet(StringComparer.Ordinal);

        var unused = api.Services.GetRequiredService<PermissionCatalog>().All.Select(permission => permission.Name).Except(required, StringComparer.Ordinal);

        Assert.Empty(unused);
    }

    [Theory]
    [InlineData(Roles.Admin)]
    [InlineData(Roles.Member)]
    public async Task An_endpoint_that_declares_nothing_lets_nobody_in(string role)
    {
        var policies = api.Services.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = api.Services.GetRequiredService<IAuthorizationService>();
        var fallback = await policies.GetFallbackPolicyAsync();

        var result = await authorization.AuthorizeAsync(TestSessions.User(role, "fallback", "Test"), fallback!);

        Assert.False(result.Succeeded);
    }
}
