using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.AppHost;

/// <summary>
/// The opt-in Grafana stack: an OpenTelemetry Collector, Prometheus with the alert rules, and Grafana
/// with the dashboards, all read from observability/. Off by default, so `aspire start` stays SQL Server,
/// the API and the web with the Aspire dashboard. `Observability__Grafana=true aspire start` turns it on.
/// </summary>
internal static class Observability
{
    public const string Switch = "Observability:Grafana";

    // Each tag was at least a week old when pinned; scripts/check-observability.mjs runs promtool from PrometheusTag.
    public const string CollectorTag = "0.166.0";
    public const string PrometheusTag = "v3.16.0";
    public const string GrafanaTag = "13.3.2";

    public static void AddObservability<TApi>(this IDistributedApplicationBuilder builder, IResourceBuilder<TApi> api)
        where TApi : IResourceWithEnvironment, IResourceWithWaitSupport
    {
        if (builder.ExecutionContext.IsPublishMode || !builder.Configuration.GetValue<bool>(Switch))
            return;

        var folder = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "..", "observability"));
        var dashboardOtlp = builder.Configuration["ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL"]
            ?? throw new InvalidOperationException($"{Switch} needs the Aspire dashboard: ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL is not set.");

        var prometheus = builder.AddContainer("prometheus", "prom/prometheus", PrometheusTag)
            .WithImageRegistry("docker.io")
            .WithBindMount(Path.Combine(folder, "prometheus"), "/etc/prometheus", isReadOnly: true)
            .WithArgs("--config.file=/etc/prometheus/prometheus.yml", "--web.enable-otlp-receiver")
            .WithHttpEndpoint(targetPort: 9090, name: "http");

        builder.AddContainer("grafana", "grafana/grafana", GrafanaTag)
            .WithImageRegistry("docker.io")
            .WithBindMount(Path.Combine(folder, "grafana", "provisioning"), "/etc/grafana/provisioning", isReadOnly: true)
            .WithBindMount(Path.Combine(folder, "grafana", "dashboards"), "/var/lib/grafana/dashboards", isReadOnly: true)
            .WithEnvironment("PROMETHEUS_URL", prometheus.GetEndpoint("http"))
            .WithEnvironment("GF_AUTH_ANONYMOUS_ENABLED", "true")
            .WithEnvironment("GF_AUTH_ANONYMOUS_ORG_ROLE", "Viewer")
            .WithEnvironment("GF_ANALYTICS_REPORTING_ENABLED", "false")
            .WithEnvironment("GF_ANALYTICS_CHECK_FOR_UPDATES", "false")
            .WithEnvironment("GF_DASHBOARDS_DEFAULT_HOME_DASHBOARD_PATH", "/var/lib/grafana/dashboards/todos.json")
            .WithHttpEndpoint(targetPort: 3000, name: "http")
            .WaitFor(prometheus);

        var collector = builder.AddContainer("otel-collector", "otel/opentelemetry-collector-contrib", CollectorTag)
            .WithImageRegistry("docker.io")
            .WithBindMount(Path.Combine(folder, "otel-collector", "config.yaml"), "/etc/otelcol-contrib/config.yaml", isReadOnly: true)
            .WithEnvironment("ASPIRE_ENDPOINT", new HostUrl(dashboardOtlp))
            .WithEnvironment("ASPIRE_API_KEY", builder.Configuration["AppHost:OtlpApiKey"] ?? string.Empty)
            .WithEnvironment("PROMETHEUS_URL", prometheus.GetEndpoint("http"))
            .WithEndpoint(targetPort: 4317, name: "otlp", scheme: "http")
            .WaitFor(prometheus);

        api.WithEnvironment("OTEL_EXPORTER_OTLP_ENDPOINT", collector.GetEndpoint("otlp"))
            .WaitFor(collector);
    }
}
