using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Bootstrap.BuildingBlocks.Persistence;

public sealed class SqlServerHealthCheck(string connectionString) : IHealthCheck
{
    private readonly string _connectionString = new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString;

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
