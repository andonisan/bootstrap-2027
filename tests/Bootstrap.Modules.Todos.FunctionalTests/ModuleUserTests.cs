using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class ModuleUserTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_running_module_uses_its_own_role()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();

        Assert.Equal(new NpgsqlConnectionStringBuilder(api.ModuleUsers.For("todos")).Username, new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString()).Username);
        Assert.True(await db.Lists.CountAsync(Ct) >= 0);
    }

    [Theory]
    [InlineData("todos", """SELECT COUNT(*) FROM todos."Lists" """, """SELECT COUNT(*) FROM notifications."Notifications" """)]
    [InlineData("notifications", """SELECT COUNT(*) FROM notifications."Notifications" """, """SELECT COUNT(*) FROM todos."Lists" """)]
    [InlineData("flags", """SELECT COUNT(*) FROM flags."Settings" """, """SELECT COUNT(*) FROM todos."Lists" """)]
    public async Task A_module_role_reads_its_own_schema_and_is_denied_another_modules(string schema, string own, string foreign)
    {
        await using var connection = new NpgsqlConnection(api.ModuleUsers.For(schema));
        await connection.OpenAsync(Ct);

        Assert.True(await CountAsync(connection, own) >= 0);
        var denied = await Assert.ThrowsAsync<PostgresException>(() => CountAsync(connection, foreign));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task A_module_role_cannot_change_another_modules_tables()
    {
        await using var connection = new NpgsqlConnection(api.ModuleUsers.For("notifications"));
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """DELETE FROM todos."Lists" """;

        var denied = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync(Ct));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
    }

    [Fact]
    public async Task A_module_role_cannot_create_a_table_in_its_own_schema_and_its_statements_have_a_timeout()
    {
        await using var connection = new NpgsqlConnection(api.ModuleUsers.For("todos"));
        await connection.OpenAsync(Ct);
        await using var create = connection.CreateCommand();
        create.CommandText = "CREATE TABLE todos.intruder (id int)";
        await using var timeout = connection.CreateCommand();
        timeout.CommandText = "SHOW statement_timeout";

        var denied = await Assert.ThrowsAsync<PostgresException>(() => create.ExecuteNonQueryAsync(Ct));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, denied.SqlState);
        Assert.Equal($"{PostgresConnectionString.CommandTimeoutSeconds}s", await timeout.ExecuteScalarAsync(Ct));
    }

    private static async Task<long> CountAsync(NpgsqlConnection connection, string query)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        return (long)(await command.ExecuteScalarAsync(Ct))!;
    }
}
