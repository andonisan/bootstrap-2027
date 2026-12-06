using Npgsql;
using Respawn;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

internal static class ModuleDatabase
{
    public static async Task EmptyAsync(string connectionString, string[] schemas, CancellationToken cancellationToken)
    {
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database;
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false }.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var exists = new NpgsqlCommand("SELECT 1 FROM pg_catalog.pg_database WHERE datname = @database", connection))
        {
            exists.Parameters.AddWithValue("database", database!);
            if (await exists.ExecuteScalarAsync(cancellationToken) is null)
                return;
        }
        await connection.ChangeDatabaseAsync(database!, cancellationToken);
        var respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter = DbAdapter.Postgres,
            SchemasToInclude = schemas,
            TablesToIgnore = ["__EFMigrationsHistory"],
        });
        await respawner.ResetAsync(connection);
    }
}
