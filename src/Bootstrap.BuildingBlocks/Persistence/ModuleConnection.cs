using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Bootstrap.BuildingBlocks.Persistence;

public sealed class ModuleConnection<TContext>
    where TContext : DbContext
{
    private ModuleConnection(string runtime, string deploy, string schema)
    {
        Runtime = runtime;
        Deploy = deploy;
        Schema = schema;
    }

    public string Runtime { get; }

    public string Deploy { get; }

    public string Schema { get; }

    public bool HasOwnRole => !string.Equals(Runtime, Deploy, StringComparison.Ordinal);

    public static ModuleConnection<TContext> From(IConfiguration configuration, string connectionName, string schema)
    {
        var deploy = PostgresConnectionString.From(configuration, connectionName);
        var own = configuration.GetConnectionString($"{connectionName}-{schema}");
        return new ModuleConnection<TContext>(own is null ? deploy : PostgresConnectionString.Limit(own), deploy, schema);
    }

    public async Task MigrateAsync(
        Func<DbContextOptions<TContext>, TContext> create, Action<NpgsqlDbContextOptionsBuilder> postgres, CancellationToken cancellationToken)
    {
        await using (var db = create(new DbContextOptionsBuilder<TContext>().UseNpgsql(Deploy, postgres).Options))
            await db.Database.MigrateAsync(cancellationToken);
        if (HasOwnRole)
            await ModuleRole.GrantAsync(Deploy, Schema, new NpgsqlConnectionStringBuilder(Runtime), cancellationToken);
    }
}
