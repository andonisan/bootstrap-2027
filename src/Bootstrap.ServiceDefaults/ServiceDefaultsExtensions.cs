using System.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Bootstrap.ServiceDefaults;

public static class ServiceDefaultsExtensions
{
    private const string HealthPath = "/health";
    private const string AlivePath = "/alive";

    // Every module and building block names its ActivitySource and Meter after its assembly, so one
    // wildcard listens to all of them. The functional tests prove each promised span and metric arrives.
    private const string OwnTelemetry = "Bootstrap.*";

    // ASP.NET Core 11 emits its server spans (with http.route and the other semantic conventions) and its metrics itself,
    // under these names: no instrumentation package is needed for the server side.
    private const string AspNetCoreSpans = "Microsoft.AspNetCore";
    private const string AspNetCoreMetrics = "Microsoft.AspNetCore.*";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();

        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        return builder;
    }

    private static void ConfigureOpenTelemetry<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics
                .AddMeter(OwnTelemetry)
                .AddMeter(AspNetCoreMetrics)
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation())
            .WithTracing(tracing => tracing
                .AddSource(OwnTelemetry)
                .AddSource(AspNetCoreSpans)
                .AddProcessor(new ProbeFilter(AspNetCoreSpans, HealthPath, AlivePath))
                .AddHttpClientInstrumentation());

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
    }

    /// <summary>Outside Development the probes answer only on this port, which the ingress does not publish.</summary>
    public const string HealthPortKey = "HealthChecks:Port";

    /// <summary>
    /// <c>/health</c> and <c>/alive</c>, without a session. In Development they answer on every port, for the AppHost and the
    /// tests. Elsewhere they are not public: they answer only on the port <c>HealthChecks:Port</c> names, which the
    /// platform's probes reach and the public listener does not, and without it they are not mapped at all.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        var port = app.Configuration.GetValue<int?>(HealthPortKey);
        if (!app.Environment.IsDevelopment() && port is null)
            return app;
        var health = app.MapHealthChecks(HealthPath).AllowAnonymous();
        var alive = app.MapHealthChecks(AlivePath, new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") }).AllowAnonymous();
        if (!app.Environment.IsDevelopment())
        {
            health.RequireHost($"*:{port}");
            alive.RequireHost($"*:{port}");
        }
        return app;
    }
}
