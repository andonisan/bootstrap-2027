using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Respawn;

namespace Bootstrap.UnitTests;

/// <summary>
/// A database of its own for one test class, on the SQL Server that <c>node scripts/verify.mjs --step test-unit</c> starts.
/// The first test creates the tables from the context's model; every test after empties them with Respawn first, so each
/// starts from an empty database without paying for a new one (Bogard, «Avoid In-Memory Databases for Tests»).
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private Respawner? _respawner;

    public string ConnectionString { get; } = new SqlConnectionStringBuilder(Server) { InitialCatalog = $"unit_{Guid.NewGuid():N}" }.ConnectionString;

    private static string Server => Environment.GetEnvironmentVariable("BOOTSTRAP_TEST_CONNECTION")
        ?? throw new InvalidOperationException(
            "BOOTSTRAP_TEST_CONNECTION is not set. Run the unit tests with `node scripts/verify.mjs --step test-unit`, which starts SQL Server and sets it.");

    internal DbContextOptions<TContext> Options<TContext>(params IInterceptor[] interceptors)
        where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseSqlServer(ConnectionString).AddInterceptors(interceptors).Options;

    /// <summary>Creates the tables of the context the first time, and empties them every time after.</summary>
    internal async Task ResetAsync(DbContext db)
    {
        await using (db)
        {
            if (_respawner is not null)
            {
                await using var connection = await OpenAsync();
                await _respawner.ResetAsync(connection);
                return;
            }
            await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        }
        await using var created = await OpenAsync();
        _respawner = await Respawner.CreateAsync(created, new RespawnerOptions { DbAdapter = DbAdapter.SqlServer });
    }

    private async Task<SqlConnection> OpenAsync()
    {
        var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = new DbContext(new DbContextOptionsBuilder().UseSqlServer(ConnectionString).Options);
        await db.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
    }
}
