using Bootstrap.BuildingBlocks.Http;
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

    public Task<TodoList?> FindListAsync(ListId listId, CancellationToken cancellationToken) =>
        Lists.Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, cancellationToken);

    public Task<TodoList?> ReadListAsync(ListId listId, CancellationToken cancellationToken) =>
        Lists.AsNoTracking().Include(list => list.Items).FirstOrDefaultAsync(list => list.Id == listId, cancellationToken);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        this.TouchChangedAggregates();
        var raised = this.RaisedDomainEvents();
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        var written = base.SaveChanges(acceptAllChangesOnSuccess);
        this.PublishDomainEvents(raised);
        return written;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        this.TouchChangedAggregates();
        var raised = this.RaisedDomainEvents();
        this.EnqueueIntegrationEvents(TodosIntegrationEvents.From);
        var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        this.PublishDomainEvents(raised);
        return written;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.AddValueObjects(typeof(TodosDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TodosDbContext).Assembly);
        modelBuilder.AddOutbox().AddIdempotentRequests();
    }
}
