using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;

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

    public bool HasOwnUser => !string.Equals(Runtime, Deploy, StringComparison.Ordinal);

    public static ModuleConnection<TContext> From(IConfiguration configuration, string connectionName, string schema)
    {
        var deploy = SqlServerConnectionString.From(configuration, connectionName);
        var own = configuration.GetConnectionString($"{connectionName}-{schema}");
        return new ModuleConnection<TContext>(own is null ? deploy : SqlServerConnectionString.Limit(own), deploy, schema);
    }

    public async Task MigrateAsync(
        Func<DbContextOptions<TContext>, TContext> create, Action<SqlServerDbContextOptionsBuilder> sqlServer, CancellationToken cancellationToken)
    {
        await using (var db = create(new DbContextOptionsBuilder<TContext>().UseSqlServer(Deploy, sqlServer).Options))
            await db.Database.MigrateAsync(cancellationToken);
        if (HasOwnUser)
            await ModuleSqlUser.GrantAsync(Deploy, Schema, new SqlConnectionStringBuilder(Runtime), cancellationToken);
    }
}
