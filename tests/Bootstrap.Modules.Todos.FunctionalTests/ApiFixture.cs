using Bootstrap.Modules.Todos.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

[assembly: AssemblyFixture(typeof(Bootstrap.Modules.Todos.FunctionalTests.ApiFixture))]

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Variable = "BOOTSTRAP_TEST_CONNECTION";

    private readonly string _connectionString = Environment.GetEnvironmentVariable(Variable)
        ?? throw new InvalidOperationException(
            $"{Variable} is not set. Run the functional tests with `node scripts/verify.mjs --step test-functional`, which starts SQL Server and sets it.");

    public TelemetryCapture Telemetry { get; } = new();

    /// <summary>Exports every metric the API has recorded so far into <see cref="Telemetry"/>.</summary>
    public void FlushMetrics() =>
        _ = Services.GetRequiredService<MeterProvider>().ForceFlush(); // Its bool is false here even when every metric arrives; the tests assert on what arrived.

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{TodosPersistence.ConnectionName}", _connectionString);
        builder.ConfigureServices(services =>
        {
            services.AddOpenTelemetry()
                .WithTracing(tracing => tracing.AddInMemoryExporter(Telemetry.SpanSink))
                .WithMetrics(metrics => metrics.AddInMemoryExporter(Telemetry.MetricSink));
            services.AddLogging(logging => logging.AddOpenTelemetry(options =>
                options.AddProcessor(new SimpleLogRecordExportProcessor(Telemetry.LogExporter))));
        });
    }

    public async ValueTask InitializeAsync()
    {
        await using var db = new TodosDbContext(new DbContextOptionsBuilder<TodosDbContext>().UseSqlServer(_connectionString).Options);
        await db.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
        _ = Services;
    }
}
