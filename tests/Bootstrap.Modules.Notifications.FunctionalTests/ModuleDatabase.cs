using Microsoft.Data.SqlClient;
using Respawn;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

internal static class ModuleDatabase
{
    public static async Task EmptyAsync(string connectionString, string[] schemas, CancellationToken cancellationToken)
    {
        var database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
        await using var connection = new SqlConnection(new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var exists = new SqlCommand("SELECT DB_ID(@database)", connection))
        {
            exists.Parameters.AddWithValue("@database", database);
            if (await exists.ExecuteScalarAsync(cancellationToken) is DBNull)
                return;
        }
        await connection.ChangeDatabaseAsync(database, cancellationToken);
        var respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.SqlServer,
            SchemasToInclude = schemas,
            TablesToIgnore = ["__EFMigrationsHistory"],
        });
        await respawner.ResetAsync(connection);
    }
}
