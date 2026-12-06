using System.Globalization;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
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
    private readonly string _connectionString = Required("BOOTSTRAP_TEST_CONNECTION");
    private readonly string _smtp = Required("BOOTSTRAP_TEST_SMTP");

    private static string Required(string variable) => Environment.GetEnvironmentVariable(variable)
        ?? throw new InvalidOperationException(
            $"{variable} is not set. Run the functional tests with `node scripts/verify.mjs --step test-functional`, which starts SQL Server and Mailpit and sets it.");

    public TelemetryCapture Telemetry { get; } = new();

    /// <summary>Each module runs on a login of its own, with rights on its schema only.</summary>
    public ModuleUsers ModuleUsers { get; }

    public ApiFixture()
    {
        ModuleUsers = new ModuleUsers(_connectionString);
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    public OutboxPolls OutboxPolls { get; } = new();

    /// <summary>A caller's bucket here: filling a list of 200 items at once is a test, not a caller.</summary>
    public const int TokenLimit = 500;

    /// <summary>Exports every metric the API has recorded so far into <see cref="Telemetry"/>.</summary>
    public void FlushMetrics() =>
        _ = Services.GetRequiredService<MeterProvider>().ForceFlush(); // Its bool is false here even when every metric arrives; the tests assert on what arrived.

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{TodosPersistence.ConnectionName}", _connectionString);
        builder.UseSetting("ConnectionStrings:mailpit", _smtp);
        builder.UseSetting("FeatureManagement:due-dates", "true");
        builder.UseSetting("Authentication:Oidc:ClientSecret", "test-secret");
        builder.UseSetting("RateLimiting:TokenLimit", TokenLimit.ToString(CultureInfo.InvariantCulture));
        foreach (var schema in ModuleUsers.Schemas)
            builder.UseSetting($"ConnectionStrings:{TodosPersistence.ConnectionName}-{schema}", ModuleUsers.For(schema));
        builder.ConfigureServices(services =>
        {
            services.ConfigureDbContext<TodosDbContext>(options => options.AddInterceptors(OutboxPolls));
            services.AddOpenTelemetry()
                .WithTracing(tracing => tracing.AddInMemoryExporter(Telemetry.SpanSink))
                .WithMetrics(metrics => metrics.AddInMemoryExporter(Telemetry.MetricSink));
            services.AddLogging(logging => logging.AddOpenTelemetry(options =>
                options.AddProcessor(new SimpleLogRecordExportProcessor(Telemetry.LogExporter))));
        });
        builder.ConfigureTestServices(services => services.AddTestSessions());
    }

    /// <summary>Every client is signed in as a member of its own, over https so the session cookie's Secure flag holds.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.SignedInAs(Roles.Member);
    }

    public async ValueTask InitializeAsync()
    {
        await ModuleDatabase.EmptyAsync(_connectionString, ModuleUsers.Schemas, TestContext.Current.CancellationToken);
        _ = Services;
    }
}
