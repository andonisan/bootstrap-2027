using Bootstrap.BuildingBlocks.Results;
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
        var created = CreatedAt.From(now);

        // Written here, so an error is a bug in this file: OrThrow.
        var release = TodoList.Create(ListName.Create("Release checklist").OrThrow(), created);
        release.AddItem(ItemDraft.Create("Write the release notes", today.AddDays(2), "user-1").OrThrow(), created).OrThrow();
        release.AddItem(ItemDraft.Create("Tag the release", today.AddDays(3), "user-2").OrThrow(), created).OrThrow();
        var announce = release.AddItem(ItemDraft.Create("Announce the release", null, null).OrThrow(), created).OrThrow();
        release.CompleteItem(announce.Id, CompletedAt.From(now)).OrThrow();

        var office = TodoList.Create(ListName.Create("Office").OrThrow(), CreatedAt.From(now.AddSeconds(1)));
        office.AddItem(ItemDraft.Create("Order coffee", today.AddDays(-1), "user-2").OrThrow(), created).OrThrow();
        office.AddItem(ItemDraft.Create("Water the plants", null, null).OrThrow(), created).OrThrow();

        db.Lists.AddRange(release, office);
        await db.SaveChangesAsync(cancellationToken);
    }
}
