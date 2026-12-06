using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Persistence;

internal sealed class TodosDbContext(DbContextOptions<TodosDbContext> options) : DbContext(options)
{
    public const string Schema = "todos";

    public DbSet<TodoList> Lists => Set<TodoList>();

    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <summary>The list with its items, tracked, or null.</summary>
    public Task<TodoList?> FindListAsync(ListId listId, CancellationToken cancellationToken) =>
        Lists.Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, cancellationToken);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        this.TouchChangedAggregates();
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        this.TouchChangedAggregates();
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.AddValueObjects(typeof(TodosDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TodosDbContext).Assembly);
        modelBuilder.AddOutbox();
    }
}
