using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Bootstrap.Modules.Todos.Persistence;

internal sealed class TodosDbContextFactory : IDesignTimeDbContextFactory<TodosDbContext>
{
    public TodosDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<TodosDbContext>()
        .UseSqlServer("Server=localhost;Database=design-time", TodosPersistence.SqlServer)
        .Options);
}
