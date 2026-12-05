using Bootstrap.Modules.Todos.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// Each module reaches SQL Server with a login of its own, which may read and write its schema and nothing else: raw
/// SQL from one module into another's tables is refused by SQL Server, whatever the C# allows.
/// </summary>
public sealed class ModuleUserTests(ApiFixture api)
{
    private const int PermissionDenied = 229;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_running_module_uses_its_own_login()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();

        Assert.Equal(new SqlConnectionStringBuilder(api.ModuleUsers.For("todos")).UserID, new SqlConnectionStringBuilder(db.Database.GetConnectionString()).UserID);
        Assert.True(await db.Lists.CountAsync(Ct) >= 0);
    }

    [Theory]
    [InlineData("todos", "SELECT COUNT(*) FROM todos.Lists", "SELECT COUNT(*) FROM notifications.Notifications")]
    [InlineData("notifications", "SELECT COUNT(*) FROM notifications.Notifications", "SELECT COUNT(*) FROM todos.Lists")]
    public async Task A_module_login_reads_its_own_schema_and_is_denied_another_modules(string schema, string own, string foreign)
    {
        await using var connection = new SqlConnection(api.ModuleUsers.For(schema));
        await connection.OpenAsync(Ct);

        Assert.True(await CountAsync(connection, own) >= 0);
        var denied = await Assert.ThrowsAsync<SqlException>(() => CountAsync(connection, foreign));
        Assert.Equal(PermissionDenied, denied.Number);
    }

    [Fact]
    public async Task A_module_login_cannot_change_another_modules_tables()
    {
        await using var connection = new SqlConnection(api.ModuleUsers.For("notifications"));
        await connection.OpenAsync(Ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM [todos].[Lists]";

        var denied = await Assert.ThrowsAsync<SqlException>(() => command.ExecuteNonQueryAsync(Ct));
        Assert.Equal(PermissionDenied, denied.Number);
    }

    private static async Task<int> CountAsync(SqlConnection connection, string query)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = query;
        return (int)(await command.ExecuteScalarAsync(Ct))!;
    }
}
