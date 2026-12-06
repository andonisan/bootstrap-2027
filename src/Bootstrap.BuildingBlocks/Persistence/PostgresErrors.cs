using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class PostgresErrors
{
    public static bool IsUniqueViolation(DbUpdateException error) => error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
