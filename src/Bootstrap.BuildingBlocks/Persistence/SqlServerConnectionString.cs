using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class SqlServerConnectionString
{
    public const int ConnectTimeoutSeconds = 5;

    public static string From(IConfiguration configuration, string name) =>
        Limit(configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"ConnectionStrings:{name} is not set; aspire start sets it."));

    public static string Limit(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock };
        builder.ConnectTimeout = Math.Min(builder.ConnectTimeout, ConnectTimeoutSeconds);
        return builder.ConnectionString;
    }
}
