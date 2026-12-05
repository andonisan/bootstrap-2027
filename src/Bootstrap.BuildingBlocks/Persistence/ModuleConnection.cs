using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>
/// The two connection strings of a module's DbContext. <see cref="Deploy"/> is the database's, <c>ConnectionStrings:{name}</c>:
/// it migrates the schema and creates the module's user. <see cref="Runtime"/> is the module's own login,
/// <c>ConnectionStrings:{name}-{schema}</c>, with rights on its schema only, so SQL that reaches into another module's
/// tables is refused by SQL Server. Without that setting the module runs on the database's connection, as before.
/// </summary>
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

    /// <summary>Whether the module has a login of its own, apart from the database's connection.</summary>
    public bool HasOwnUser => !string.Equals(Runtime, Deploy, StringComparison.Ordinal);

    public static ModuleConnection<TContext> From(IConfiguration configuration, string connectionName, string schema)
    {
        var deploy = SqlServerConnectionString.From(configuration, connectionName);
        var own = configuration.GetConnectionString($"{connectionName}-{schema}");
        return new ModuleConnection<TContext>(own is null ? deploy : SqlServerConnectionString.Limit(own), deploy, schema);
    }

    /// <summary>Applies the module's migrations with the deploy connection, then gives the module's login its rights.</summary>
    public async Task MigrateAsync(
        Func<DbContextOptions<TContext>, TContext> create, Action<SqlServerDbContextOptionsBuilder> sqlServer, CancellationToken cancellationToken)
    {
        await using (var db = create(new DbContextOptionsBuilder<TContext>().UseSqlServer(Deploy, sqlServer).Options))
            await db.Database.MigrateAsync(cancellationToken);
        if (HasOwnUser)
            await ModuleSqlUser.GrantAsync(Deploy, Schema, new SqlConnectionStringBuilder(Runtime), cancellationToken);
    }
}
