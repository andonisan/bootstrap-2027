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
    /// <summary>
    /// The gate and the catalog of every flag registered with <see cref="AddFeatureFlag"/>, with the targeting filter
    /// matching the session's user. The state is read from the <c>FeatureManagement</c> section unless a module replaces
    /// the <see cref="IFeatureDefinitionProvider"/>, as the Flags module does for the kinds it stores.
    /// </summary>
    public static void AddFeatureFlags(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddFeatureManagement().WithTargeting<SessionTargeting>();
        builder.Services.AddSingleton(services => new FeatureFlagCatalog(services.GetServices<FeatureFlag>()));
        builder.Services.AddSingleton<IFlagGate, FlagGate>();
    }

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
    /// </summary>
    public static void MapFeatureFlags(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/features", OnAsync)
            .WithTags("Features").WithName("GetFeatures")
            .WithSummary("The keys of the feature flags that are on for the caller, in order. A flag that is off is not listed.")
            .AllowAnonymous();

    private static async Task<Ok<IReadOnlyList<string>>> OnAsync(IFlagGate gate, CancellationToken ct) =>
        TypedResults.Ok(await gate.OnAsync(ct));
}
