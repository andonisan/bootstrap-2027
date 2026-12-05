using Bootstrap.Modules.Todos.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

[assembly: AssemblyFixture(typeof(Bootstrap.Modules.Todos.FunctionalTests.ApiFixture))]

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string Variable = "BOOTSTRAP_TEST_CONNECTION";

    private readonly string _connectionString = Environment.GetEnvironmentVariable(Variable)
        ?? throw new InvalidOperationException(
            $"{Variable} is not set. Run the functional tests with `node scripts/verify.mjs --step test-functional`, which starts SQL Server and sets it.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{TodosPersistence.ConnectionName}", _connectionString);
    }

    public async ValueTask InitializeAsync()
    {
        await using var db = new TodosDbContext(new DbContextOptionsBuilder<TodosDbContext>().UseSqlServer(_connectionString).Options);
        await db.Database.EnsureDeletedAsync(TestContext.Current.CancellationToken);
        _ = Services;
    }
}
