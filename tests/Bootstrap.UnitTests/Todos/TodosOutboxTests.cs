using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodosOutboxTests
{
    private static TodosDbContext NewContext(string? database = null) =>
        new(new DbContextOptionsBuilder<TodosDbContext>().UseInMemoryDatabase(database ?? Guid.NewGuid().ToString()).Options);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Saving_a_change_writes_its_integration_events_to_the_outbox_with_it()
    {
        await using var db = NewContext();
        var list = A.List();
        var item = A.AddTo(list, assignee: "ana");
        list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        db.Lists.Add(list);

        await db.SaveChangesAsync(Ct);

        var types = await db.Outbox.OrderBy(message => message.Type).Select(message => message.Type).ToListAsync(Ct);
        Assert.Equal([typeof(Assignment).FullName!, typeof(Completion).FullName!], types);
        Assert.Empty(list.DomainEvents);
    }

    [Fact]
    public void The_synchronous_save_writes_them_too()
    {
        using var db = NewContext();
        var list = A.List();
        A.AddTo(list, assignee: "ana");
        db.Lists.Add(list);

        db.SaveChanges();

        var message = Assert.Single(db.Set<OutboxMessage>());
        Assert.Equal(typeof(Assignment).FullName, message.Type);
    }

    [Fact]
    public async Task The_value_objects_are_stored_as_their_values_and_read_back()
    {
        var database = Guid.NewGuid().ToString();
        var list = A.List("Garden");
        var item = A.AddTo(list, "Cut the grass", new DateOnly(2027, 3, 4), "ana");
        await using (var db = NewContext(database))
        {
            db.Lists.Add(list);
            await db.SaveChangesAsync(Ct);
        }

        await using var read = NewContext(database);
        var stored = await read.Lists.Include(l => l.Items).SingleAsync(l => l.Id == list.Id, Ct);

        Assert.Equal(list.Name, stored.Name);
        var storedItem = Assert.Single(stored.Items);
        Assert.Equal((item.Id, item.Title, item.DueDate, item.Assignee, item.CreatedAt), (storedItem.Id, storedItem.Title, storedItem.DueDate, storedItem.Assignee, storedItem.CreatedAt));
    }

    [Fact]
    public async Task A_change_to_an_item_updates_its_list_so_the_list_version_is_checked()
    {
        var database = Guid.NewGuid().ToString();
        var list = A.List();
        await using (var db = NewContext(database))
        {
            db.Lists.Add(list);
            await db.SaveChangesAsync(Ct);
        }
        await using var change = NewContext(database);
        var loaded = await change.Lists.Include(l => l.Items).SingleAsync(Ct);
        var untouched = await change.Lists.CountAsync(Ct);

        loaded.AddItem(A.Draft(), A.Created).OrThrow();
        change.TouchChangedAggregates();

        Assert.Equal(1, untouched);
        Assert.Equal(EntityState.Modified, change.Entry(loaded).State);
    }

    [Fact]
    public async Task An_unchanged_list_stays_unchanged()
    {
        var database = Guid.NewGuid().ToString();
        await using (var db = NewContext(database))
        {
            var list = A.List();
            A.AddTo(list);
            db.Lists.Add(list);
            await db.SaveChangesAsync(Ct);
        }
        await using var read = NewContext(database);
        var loaded = await read.Lists.Include(l => l.Items).SingleAsync(Ct);

        read.TouchChangedAggregates();

        Assert.Equal(EntityState.Unchanged, read.Entry(loaded).State);
    }
}
