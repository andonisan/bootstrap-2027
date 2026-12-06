using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>The SQL Server error numbers the code reacts to, in one place.</summary>
public static class SqlServerErrors
{
    /// <summary>A save refused by a primary key or a unique index: 2627 or 2601.</summary>
    public static bool IsDuplicateKey(DbUpdateException error) => error.InnerException is SqlException { Number: 2627 or 2601 };
}
