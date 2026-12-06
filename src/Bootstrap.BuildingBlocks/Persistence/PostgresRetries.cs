using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class PostgresRetries
{
    public const int MaxRetryCount = 2;

    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(2);

    public static NpgsqlDbContextOptionsBuilder Briefly(NpgsqlDbContextOptionsBuilder npgsql) =>
        npgsql.EnableRetryOnFailure(MaxRetryCount, MaxRetryDelay, errorCodesToAdd: null);
}
