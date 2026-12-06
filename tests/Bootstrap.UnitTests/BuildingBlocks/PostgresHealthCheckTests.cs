using System.Net;
using System.Net.Sockets;
using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class PostgresHealthCheckTests
{
    [Fact]
    public void Two_modules_on_one_database_add_one_check()
    {
        var services = new ServiceCollection();

        PostgresHealthCheck.AddTo(services, "bootstrap", "Host=db");
        PostgresHealthCheck.AddTo(services, "bootstrap", "Host=db");
        PostgresHealthCheck.AddTo(services, "other", "Host=other");

        using var provider = services.BuildServiceProvider();
        var names = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations.Select(registration => registration.Name);
        Assert.Equal(["bootstrap-postgres", "other-postgres"], names);
    }

    [Fact]
    public async Task A_server_that_does_not_answer_the_login_fails_the_check_within_the_connect_timeout()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = ((IPEndPoint)silent.LocalEndpoint).Port;
        var check = new PostgresHealthCheck($"Host=127.0.0.1;Port={port};Timeout=1;SSL Mode=Disable;Pooling=true");
        var started = TimeProvider.System.GetTimestamp();

        await Assert.ThrowsAsync<NpgsqlException>(() => check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken));

        Assert.InRange(TimeProvider.System.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }

    [Fact]
    [Trait("Size", "medium")]
    public async Task A_server_that_answers_passes_the_check()
    {
        var server = Environment.GetEnvironmentVariable("BOOTSTRAP_TEST_CONNECTION")
            ?? throw new InvalidOperationException("BOOTSTRAP_TEST_CONNECTION is not set. Run the unit tests with `node scripts/verify.mjs --step test-unit`.");

        var result = await new PostgresHealthCheck(server).CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }
}
