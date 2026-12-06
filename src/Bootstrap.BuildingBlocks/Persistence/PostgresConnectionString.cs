using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class PostgresConnectionString
{
    public const int ConnectTimeoutSeconds = 5;

    public const int CommandTimeoutSeconds = 10;

    public static string From(IConfiguration configuration, string name) =>
        Limit(configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"ConnectionStrings:{name} is not set; aspire start sets it."));

    public static string Limit(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        builder.Timeout = AtMost(builder.Timeout, ConnectTimeoutSeconds);
        builder.CommandTimeout = AtMost(builder.CommandTimeout, CommandTimeoutSeconds);
        return builder.ConnectionString;
    }

    private static int AtMost(int configured, int limit) => configured > 0 && configured < limit ? configured : limit;
}
