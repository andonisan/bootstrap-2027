using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>
/// The connection string every module opens SQL Server with. Modules on one database get the same string, so they share
/// one SqlClient pool: a pool opened with another string keeps its own connections and its own errors.
/// </summary>
public static class SqlServerConnectionString
{
    // Opening a connection is not cancellable once the pool starts the login, so it is short: a request can end near its timeout.
    public const int ConnectTimeoutSeconds = 5;

    public static string From(IConfiguration configuration, string name) =>
        Limit(configuration.GetConnectionString(name)
            ?? throw new InvalidOperationException($"ConnectionStrings:{name} is not set; aspire start sets it."));

    /// <summary>
    /// The connect timeout is never longer than <see cref="ConnectTimeoutSeconds"/>. The pool never blocks: by default, after
    /// a failed open SqlClient fails every open for up to a minute with the same error, without trying, so the outbox
    /// dispatcher's polls against a stopped SQL Server would keep the API failing after SQL Server is back.
    /// </summary>
    public static string Limit(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString) { PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock };
        builder.ConnectTimeout = Math.Min(builder.ConnectTimeout, ConnectTimeoutSeconds);
        return builder.ConnectionString;
    }
}
