using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Persistence;

internal sealed class TodosDbContext(DbContextOptions<TodosDbContext> options) : DbContext(options)
{
    public const string Schema = "todos";

    public DbSet<TodoList> Lists => Set<TodoList>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TodosDbContext).Assembly);
        modelBuilder.AddOutbox();
    }
}
