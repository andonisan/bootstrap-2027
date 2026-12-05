using System.ComponentModel.DataAnnotations;
using Bootstrap.BuildingBlocks.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.BuildingBlocks.Chaos;

/// <summary>
/// Fault injection for the chaos cases in docs/chaos.md. It exists only in Development with <c>Chaos:Enabled</c> set,
/// which the AppHost's chaos commands do; in any other environment nothing is registered and /_chaos is a 404.
/// </summary>
public static class ChaosExtensions
{
    public const string EnabledKey = "Chaos:Enabled";
    public const string Path = "/_chaos";

    public static bool IsChaosAllowed(this IHostApplicationBuilder builder) =>
        builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>(EnabledKey);

    public static void AddChaos(this IHostApplicationBuilder builder)
    {
        if (!builder.IsChaosAllowed())
            return;

        builder.Services.AddSingleton<ChaosSwitch>();
        builder.Services.TryAddSingleton(TimeProvider.System);
    }

    public static void UseChaos(this WebApplication app)
    {
        var chaos = app.Services.GetService<ChaosSwitch>();
        if (chaos is null)
            return;

        app.UseMiddleware<ChaosMiddleware>();

        var group = app.MapGroup(Path).ExcludeFromDescription();
        group.MapGet("/", () => TypedResults.Ok(chaos.State));
        group.MapPost("/latency", (LatencyRequest request) => Switch(chaos, new ChaosState(ChaosFault.Latency, request.Milliseconds)))
            .AddEndpointFilter<ValidationFilter<LatencyRequest>>();
        group.MapPost("/errors", () => Switch(chaos, new ChaosState(ChaosFault.Errors, 0)));
        group.MapPost("/off", () => Switch(chaos, ChaosState.Off));
    }

    private static Ok<ChaosState> Switch(ChaosSwitch chaos, ChaosState state)
    {
        chaos.Set(state);
        return TypedResults.Ok(state);
    }

    internal sealed record LatencyRequest([property: Range(1, 600_000)] int Milliseconds);
}
