using Microsoft.Data.SqlClient;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>
/// Creates a module's SQL Server login and its user in the database, or resets the password of a login that exists,
/// and grants it SELECT, INSERT, UPDATE and DELETE on its schema and nothing else.
/// </summary>
internal static class ModuleSqlUser
{
    public static async Task GrantAsync(string deploy, string schema, SqlConnectionStringBuilder module, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(module.UserID) || string.IsNullOrEmpty(module.Password))
            throw new InvalidOperationException($"The connection string of the {schema} module names no User ID and Password to create.");

        await using var connection = new SqlConnection(deploy);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        // The names and the password travel as parameters; QUOTENAME and the doubled quote make them safe inside the dynamic SQL.
        command.CommandText = """
            DECLARE @sql nvarchar(max);
            DECLARE @secret nvarchar(max) = N'''' + REPLACE(@password, N'''', N'''''') + N'''';
            IF SUSER_ID(@login) IS NULL
                SET @sql = N'CREATE LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + @secret + N', CHECK_POLICY = OFF';
            ELSE
                SET @sql = N'ALTER LOGIN ' + QUOTENAME(@login) + N' WITH PASSWORD = ' + @secret;
            EXEC (@sql);
            IF USER_ID(@login) IS NULL
            BEGIN
                SET @sql = N'CREATE USER ' + QUOTENAME(@login) + N' FOR LOGIN ' + QUOTENAME(@login) + N' WITH DEFAULT_SCHEMA = ' + QUOTENAME(@schema);
                EXEC (@sql);
            END
            SET @sql = N'GRANT SELECT, INSERT, UPDATE, DELETE ON SCHEMA::' + QUOTENAME(@schema) + N' TO ' + QUOTENAME(@login);
            EXEC (@sql);
            """;
        command.Parameters.AddWithValue("@login", module.UserID);
        command.Parameters.AddWithValue("@password", module.Password);
        command.Parameters.AddWithValue("@schema", schema);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
