using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Flags.Persistence;

internal sealed class FlagsDbContext(DbContextOptions<FlagsDbContext> options) : DbContext(options)
{
    public const string Schema = "flags";

    public DbSet<FlagSetting> Settings => Set<FlagSetting>();

    public DbSet<FlagChange> Changes => Set<FlagChange>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var raised = Audit();
        var written = base.SaveChanges(acceptAllChangesOnSuccess);
        this.PublishDomainEvents(raised);
        return written;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var raised = Audit();
        var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        this.PublishDomainEvents(raised);
        return written;
    }

    /// <summary>Each <see cref="FlagChanged"/> becomes a row of the audit, in the same transaction as the change it records.</summary>
    private IReadOnlyList<IDomainEvent> Audit()
    {
        this.TouchChangedAggregates();
        var raised = this.RaisedDomainEvents();
        foreach (var changed in raised.OfType<FlagChanged>())
            Changes.Add(FlagChange.Of(changed));
        foreach (var root in ChangeTracker.Entries<AggregateRoot>().Select(entry => entry.Entity).ToArray())
            root.ClearDomainEvents();
        return raised;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.AddValueObjects(typeof(FlagsDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FlagsDbContext).Assembly);
    }
}
