using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodosIntegrationEventsTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid ListId = Guid.CreateVersion7(Now);
    private static readonly Guid ItemId = Guid.CreateVersion7(Now);

    [Fact]
    public void An_assignment_becomes_a_TodoItemAssigned_with_a_new_message_id()
    {
        var mapped = Assert.IsType<TodoItemAssigned>(TodosIntegrationEvents.From(new ItemAssigned(ListId, ItemId, "Door", "ana", new DateOnly(2027, 3, 4), Now)));

        Assert.Equal(new TodoItemAssigned(mapped.Id, Now, ListId, ItemId, "Door", "ana", new DateOnly(2027, 3, 4)), mapped);
        Assert.NotEqual(Guid.Empty, mapped.Id);
        Assert.NotEqual(ItemId, mapped.Id);
    }

    [Fact]
    public void A_completion_becomes_a_TodoItemCompleted()
    {
        var mapped = Assert.IsType<TodoItemCompleted>(TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, "Door", null, Now)));

        Assert.Equal(new TodoItemCompleted(mapped.Id, Now, ListId, ItemId, "Door", null), mapped);
    }

    [Fact]
    public void Two_events_get_two_message_ids()
    {
        var first = TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, "Door", null, Now));
        var second = TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, "Door", null, Now));

        Assert.NotEqual(first!.Id, second!.Id);
    }

    [Fact]
    public void Another_domain_event_stays_inside_the_module()
    {
        Assert.Null(TodosIntegrationEvents.From(new Unpublished()));
    }

    private sealed record Unpublished : IDomainEvent;
}
