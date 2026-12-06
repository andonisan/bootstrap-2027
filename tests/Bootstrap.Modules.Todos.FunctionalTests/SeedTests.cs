using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class SeedTests(ApiFixture api)
{
    [Fact]
    public async Task The_development_seed_ran_at_startup_and_does_not_run_twice()
    {
        var ct = TestContext.Current.CancellationToken;

        var module = new TodosModule();
        await module.SeedDevelopmentAsync(api.Services, ct);

        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();
        var seeded = await db.Lists.Include(list => list.Items).SingleAsync(list => list.Name == ListName.Create("Release checklist").OrThrow(), ct);
        Assert.Equal(3, seeded.Items.Count);
        Assert.Single(seeded.Items, item => item.State == ItemState.Done);
        Assert.Equal("Todos", module.Name);
    }
}
