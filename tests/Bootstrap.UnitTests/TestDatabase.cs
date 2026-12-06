using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Respawn;

namespace Bootstrap.UnitTests;

public sealed class TestDatabase : IAsyncDisposable
{
    private Respawner? _respawner;

    public string ConnectionString { get; } = new NpgsqlConnectionStringBuilder(Server) { Database = $"unit_{Guid.NewGuid():N}" }.ConnectionString;

    private static string Server => Environment.GetEnvironmentVariable("BOOTSTRAP_TEST_CONNECTION")
        ?? throw new InvalidOperationException(
            "BOOTSTRAP_TEST_CONNECTION is not set. Run the unit tests with `node scripts/verify.mjs --step test-unit`, which starts PostgreSQL and sets it.");

    internal DbContextOptions<TContext> Options<TContext>(params IInterceptor[] interceptors)
        where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>().UseNpgsql(ConnectionString).AddInterceptors(interceptors).Options;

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
        _respawner = await Respawner.CreateAsync(created, new RespawnerOptions { DbAdapter = DbAdapter.Postgres });
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = new DbContext(new DbContextOptionsBuilder().UseNpgsql(ConnectionString).Options);
        await db.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
    }
}
