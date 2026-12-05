using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Persistence;

internal sealed class TodosDbContext(DbContextOptions<TodosDbContext> options) : DbContext(options)
{
    public const string Schema = "todos";

    public DbSet<TodoList> Lists => Set<TodoList>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TodosDbContext).Assembly);
    }
}
