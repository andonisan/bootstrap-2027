using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.Modules.Todos.Persistence;

internal static class TodosSeed
{
    public static async Task RunAsync(TodosDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await db.Lists.AnyAsync(cancellationToken))
            return;

        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var release = TodoList.Create("Release checklist", now);
        release.AddItem("Write the release notes", today.AddDays(2), "user-1", now);
        release.AddItem("Tag the release", today.AddDays(3), "user-2", now);
        release.AddItem("Announce the release", null, null, now).Complete(now);

        var office = TodoList.Create("Office", now.AddSeconds(1));
        office.AddItem("Order coffee", today.AddDays(-1), "user-2", now);
        office.AddItem("Water the plants", null, null, now);

        db.Lists.AddRange(release, office);
        await db.SaveChangesAsync(cancellationToken);
    }
}
