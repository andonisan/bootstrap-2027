using System.Globalization;
using Npgsql;

namespace Bootstrap.BuildingBlocks.Persistence;

internal static class ModuleRole
{
    public static readonly TimeSpan StatementTimeout = TimeSpan.FromSeconds(PostgresConnectionString.CommandTimeoutSeconds);

    private const string Settings = """
        SELECT set_config('bootstrap.role', @login, true),
               set_config('bootstrap.password', @password, true),
               set_config('bootstrap.schema', @schema, true),
               set_config('bootstrap.timeout', @timeout, true)
        """;

    private const string Grant = """
        DO $grant$
        DECLARE
            login text := current_setting('bootstrap.role');
            secret text := current_setting('bootstrap.password');
            target text := current_setting('bootstrap.schema');
        BEGIN
            IF EXISTS (SELECT FROM pg_catalog.pg_roles WHERE rolname = login) THEN
                EXECUTE format('ALTER ROLE %I WITH LOGIN PASSWORD %L', login, secret);
            ELSE
                EXECUTE format('CREATE ROLE %I WITH LOGIN PASSWORD %L', login, secret);
            END IF;
            EXECUTE format('ALTER ROLE %I SET search_path = %I', login, target);
            EXECUTE format('ALTER ROLE %I SET statement_timeout = %L', login, current_setting('bootstrap.timeout'));
            EXECUTE format('GRANT USAGE ON SCHEMA %I TO %I', target, login);
            EXECUTE format('GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA %I TO %I', target, login);
        END
        $grant$
        """;

    public static async Task GrantAsync(string deploy, string schema, NpgsqlConnectionStringBuilder module, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(module.Username) || string.IsNullOrEmpty(module.Password))
            throw new InvalidOperationException($"The connection string of the {schema} module names no Username and Password to create.");

        await using var connection = new NpgsqlConnection(deploy);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);
        var settings = new NpgsqlBatchCommand(Settings);
        settings.Parameters.AddWithValue("login", module.Username);
        settings.Parameters.AddWithValue("password", module.Password);
        settings.Parameters.AddWithValue("schema", schema);
        settings.Parameters.AddWithValue("timeout", $"{StatementTimeout.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)}ms");
        batch.BatchCommands.Add(settings);
        batch.BatchCommands.Add(new NpgsqlBatchCommand(Grant));
        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
