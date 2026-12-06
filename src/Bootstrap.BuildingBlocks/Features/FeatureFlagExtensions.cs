using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.FeatureManagement;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>Feature flags: the catalog, the gate, the endpoint guard and the list the web reads.</summary>
public static class FeatureFlagExtensions
{
    /// <summary>The gate and the catalog of every flag registered with <see cref="AddFeatureFlag"/>. The state is read from the <c>FeatureManagement</c> section.</summary>
    public static void AddFeatureFlags(this IHostApplicationBuilder builder)
    {
        builder.Services.AddFeatureManagement();
        builder.Services.AddSingleton(services => new FeatureFlagCatalog(services.GetServices<FeatureFlag>()));
        builder.Services.AddSingleton<IFlagGate, FlagGate>();
        builder.Services.AddPermission(ManageFlags);
    }

    /// <summary>Managing the flags: today, reading every flag of the catalog and its state; the admin screen of the next phase changes them.</summary>
    public static readonly Permission ManageFlags = new("flags.manage", "Read and change the feature flags of the catalog.", Roles.Admin);

    public static IServiceCollection AddFeatureFlag(this IServiceCollection services, FeatureFlag flag) => services.AddSingleton(flag);

    /// <summary>
    /// While the flag is off, the endpoint answers 404, the same as a route that does not exist. The check wraps the
    /// endpoint's whole request delegate, so it runs before the body is read and before any filter or validation.
    /// </summary>
    public static TBuilder RequireFlag<TBuilder>(this TBuilder builder, FeatureFlag flag)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(flag);
        builder.Add(endpoint =>
        {
            endpoint.Metadata.Add(flag);
            var next = endpoint.RequestDelegate
                ?? throw new InvalidOperationException($"{endpoint.DisplayName} has no request delegate to guard with the flag '{flag.Key}'.");
            endpoint.RequestDelegate = async context =>
            {
                var gate = context.RequestServices.GetRequiredService<IFlagGate>();
                if (await gate.IsOnAsync(flag, context.RequestAborted))
                    await next(context);
                else
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
            };
        });
        return builder;
    }

    /// <summary>
    /// <c>GET /api/features</c>: the keys of the flags that are on for whoever calls, for the web to show or hide what they
    /// gate. Anyone may ask, signed in or not: it lists what is on for the caller and nothing else.
    /// <c>GET /api/admin/flags</c>: every flag of the catalog with its state, for whoever manages them.
    /// </summary>
    public static void MapFeatureFlags(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/features", OnAsync)
            .WithTags("Features").WithName("GetFeatures")
            .WithSummary("The keys of the feature flags that are on for the caller, in order. A flag that is off is not listed.")
            .AllowAnonymous();
        endpoints.MapGet("/api/admin/flags", CatalogAsync)
            .WithTags("Features").WithName("GetFlagCatalog")
            .WithSummary("Every feature flag of the catalog, in order, with its owner, its remove-by day and whether it is on.")
            .RequirePermission(ManageFlags)
            .RequireSensitiveRateLimit();
    }

    private static async Task<Ok<IReadOnlyList<string>>> OnAsync(IFlagGate gate, CancellationToken ct) =>
        TypedResults.Ok(await gate.OnAsync(ct));

    private static async Task<Ok<FlagState[]>> CatalogAsync(FeatureFlagCatalog catalog, IFlagGate gate, CancellationToken ct)
    {
        var states = new List<FlagState>();
        foreach (var flag in catalog.Flags.OrderBy(flag => flag.Key, StringComparer.Ordinal))
            states.Add(new FlagState(flag.Key, flag.Description, flag.Owner, flag.RemoveBy, await gate.IsOnAsync(flag, ct)));
        return TypedResults.Ok(states.ToArray());
    }

    /// <summary>A flag of the catalog, with its owner and remove-by day, and whether it is on for this caller now.</summary>
    public sealed record FlagState(string Key, string Description, string Owner, DateOnly RemoveBy, bool On);
}
