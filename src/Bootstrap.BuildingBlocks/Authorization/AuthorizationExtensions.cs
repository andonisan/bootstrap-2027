using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bootstrap.BuildingBlocks.Authorization;

/// <summary>Permissions: the catalog the modules fill, the policy of each permission by its name, and the endpoint guard.</summary>
public static class AuthorizationExtensions
{
    public static IServiceCollection AddPermissions(this IServiceCollection services)
    {
        services.AddAuthorization(options => options.FallbackPolicy = PermissionPolicies.DenyByDefault);
        services.TryAddSingleton(provider => new PermissionCatalog(provider.GetServices<Permission>()));
        services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicies>();
        services.AddHttpContextAccessor();
        services.TryAddSingleton<ICaller, SessionCaller>();
        return services;
    }

    public static IServiceCollection AddPermission(this IServiceCollection services, Permission permission) => services.AddSingleton(permission);

    /// <summary>Without a session the endpoint answers 401; with roles that do not grant the permission, 403.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, Permission permission)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(permission);
        builder.RequireAuthorization(permission.Policy);
        builder.WithMetadata(permission);
        return builder;
    }
}
