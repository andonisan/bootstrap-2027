using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class SqlServerErrors
{
    public static bool IsDuplicateKey(DbUpdateException error) => error.InnerException is SqlException { Number: 2627 or 2601 };
}
