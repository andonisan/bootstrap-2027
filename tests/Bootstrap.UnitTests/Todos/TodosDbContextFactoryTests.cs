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
}
