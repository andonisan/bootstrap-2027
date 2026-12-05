using System.Net;
using System.Net.Sockets;
using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class SqlServerHealthCheckTests
{
    [Fact]
    public void Two_modules_on_one_database_add_one_check()
    {
        var services = new ServiceCollection();

        SqlServerHealthCheck.AddTo(services, "bootstrap", "Server=db");
        SqlServerHealthCheck.AddTo(services, "bootstrap", "Server=db");
        SqlServerHealthCheck.AddTo(services, "other", "Server=other");

        using var provider = services.BuildServiceProvider();
        var names = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations.Select(registration => registration.Name);
        Assert.Equal(["bootstrap-sql", "other-sql"], names);
    }

    [Fact]
    public async Task A_server_that_does_not_answer_the_login_fails_the_check_within_the_connect_timeout()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = ((IPEndPoint)silent.LocalEndpoint).Port;
        var check = new SqlServerHealthCheck($"Server=127.0.0.1,{port};Connect Timeout=1;Encrypt=false;Pooling=true");
        var started = TimeProvider.System.GetTimestamp();

        await Assert.ThrowsAsync<SqlException>(() => check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken));

        Assert.InRange(TimeProvider.System.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }
}
