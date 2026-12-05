using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>
/// One health check per database, whatever the number of modules on it. Each check logs in on a connection of its own,
/// outside the pool: a pooled connection to a frozen SQL Server can wait forever on its first read (docs/chaos.md), and
/// the outbox dispatcher keeps one in the pool. A login is bounded by the connect timeout and by the check's token.
/// </summary>
public sealed class SqlServerHealthCheck(string connectionString) : IHealthCheck
{
    private readonly string _connectionString = new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;

    /// <summary>Adds the check for the database behind <paramref name="connectionName"/>, once however many modules ask.</summary>
    public static void AddTo(IServiceCollection services, string connectionName, string connectionString)
    {
        var name = $"{connectionName}-sql";
        services.AddHealthChecks();
        services.Configure<HealthCheckServiceOptions>(options =>
        {
            if (options.Registrations.All(registration => registration.Name != name))
                options.Registrations.Add(new HealthCheckRegistration(name, new SqlServerHealthCheck(connectionString), failureStatus: null, tags: null));
        });
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1";
        await command.ExecuteScalarAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
