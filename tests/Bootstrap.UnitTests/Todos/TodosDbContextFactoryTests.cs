using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodosDbContextFactoryTests
{
    [Fact]
    public void The_design_time_context_uses_sql_server_and_the_module_schema()
    {
        using var db = new TodosDbContextFactory().CreateDbContext([]);

        Assert.True(db.Database.IsSqlServer());
        Assert.Equal(TodosDbContext.Schema, db.Model.GetDefaultSchema());
    }

    [Fact]
    public void The_migrations_match_the_model()
    {
        // A change to an entity, a value object or a converter without its migration fails here, before any database runs.
        using var db = new TodosDbContextFactory().CreateDbContext([]);

        Assert.False(db.Database.HasPendingModelChanges(), "The Todos model has changes no migration covers: run dotnet ef migrations add.");
    }
}
