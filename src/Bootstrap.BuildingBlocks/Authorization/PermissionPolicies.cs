using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Authorization;

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

/// <summary>Met when the caller's roles grant the permission, through the <see cref="PermissionCatalog"/>.</summary>
internal sealed class PermissionHandler(PermissionCatalog catalog) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (catalog.Of(context.User).Contains(requirement.Permission, StringComparer.Ordinal))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}

/// <summary>Builds <c>permission:&lt;name&gt;</c> policies on demand; the fallback denies an endpoint that declares nothing.</summary>
internal sealed class PermissionPolicies(IOptions<AuthorizationOptions> options, PermissionCatalog catalog) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _default = new(options);

    public const string Prefix = "permission:";

    /// <summary>Denies everyone: a caller who is not signed in gets a 401, one who is gets a 403.</summary>
    public static AuthorizationPolicy DenyByDefault { get; } = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireAssertion(_ => false)
        .Build();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(Prefix, StringComparison.Ordinal))
            return _default.GetPolicyAsync(policyName);
        var permission = policyName[Prefix.Length..];
        if (!catalog.Contains(permission))
            throw new InvalidOperationException($"An endpoint requires the permission '{permission}', which no module registered.");
        return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(permission))
            .Build());
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _default.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _default.GetFallbackPolicyAsync();
}
