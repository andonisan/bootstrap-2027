using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.FeatureManagement;

namespace Bootstrap.BuildingBlocks.Features;

public static class FeatureFlagExtensions
{
    public static void AddFeatureFlags(this IHostApplicationBuilder builder)
    {
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddFeatureManagement().WithTargeting<SessionTargeting>();
        builder.Services.AddSingleton(services => new FeatureFlagCatalog(services.GetServices<FeatureFlag>()));
        builder.Services.AddSingleton<IFlagGate, FlagGate>();
    }

    public static IServiceCollection AddFeatureFlag(this IServiceCollection services, FeatureFlag flag) => services.AddSingleton(flag);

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

    public static void MapFeatureFlags(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/features", OnAsync)
            .WithTags("Features").WithName("GetFeatures")
            .WithSummary("The keys of the feature flags that are on for the caller, in order. A flag that is off is not listed.")
            .AllowAnonymous();

    private static async Task<Ok<IReadOnlyList<string>>> OnAsync(IFlagGate gate, CancellationToken ct) =>
        TypedResults.Ok(await gate.OnAsync(ct));
}
