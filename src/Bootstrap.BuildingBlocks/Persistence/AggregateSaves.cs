using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bootstrap.BuildingBlocks.Persistence;

public static class AggregateSaves
{
    public static void TouchChangedAggregates(this DbContext db)
    {
        var roots = db.ChangeTracker.Entries<AggregateRoot>().Where(root => root.State == EntityState.Unchanged).ToArray();
        foreach (var root in roots.Where(root => root.Navigations.Any(navigation => HasChanges(db, navigation))))
        {
            var property = root.Properties.First(p => !p.Metadata.IsPrimaryKey() && p.Metadata.ValueGenerated == ValueGenerated.Never);
            property.IsModified = true;
        }
    }

    private static bool HasChanges(DbContext db, NavigationEntry navigation) => navigation switch
    {
        CollectionEntry collection => collection.CurrentValue?.Cast<object>().Any(entity => db.Entry(entity).State != EntityState.Unchanged) ?? false,
        ReferenceEntry reference => reference.TargetEntry is { State: not EntityState.Unchanged },
        _ => false,
    };

    public static async Task<Result<T>> SaveAsync<T>(this DbContext db, T saved, Error conflict, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return saved;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return conflict;
        }
    }
}
