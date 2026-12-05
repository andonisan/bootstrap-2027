using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodosOutboxTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static TodosDbContext NewContext() =>
        new(new DbContextOptionsBuilder<TodosDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Saving_a_change_writes_its_integration_events_to_the_outbox_with_it()
    {
        await using var db = NewContext();
        var list = TodoList.Create("Home", Now);
        var item = list.AddItem("Fix the door", null, "ana", Now);
        item.Complete(Now);
        db.Lists.Add(list);

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var types = await db.Outbox.OrderBy(message => message.Type).Select(message => message.Type).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([typeof(TodoItemAssigned).FullName!, typeof(TodoItemCompleted).FullName!], types);
        Assert.Empty(item.DomainEvents);
    }

    [Fact]
    public void The_synchronous_save_writes_them_too()
    {
        using var db = NewContext();
        var list = TodoList.Create("Home", Now);
        list.AddItem("Fix the door", null, "ana", Now);
        db.Lists.Add(list);

        db.SaveChanges();

        var message = Assert.Single(db.Set<OutboxMessage>());
        Assert.Equal(typeof(TodoItemAssigned).FullName, message.Type);
    }
}
