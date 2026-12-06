using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodosIntegrationEventsTests
{
    private static readonly ListId ListId = ListId.New(A.Created);
    private static readonly ItemId ItemId = ItemId.New(A.Created);
    private static readonly Title Door = Title.Create("Door").OrThrow();
    private static readonly Assignee Ana = Assignee.Create("ana").OrThrow();
    private static readonly OccurredAt At = OccurredAt.From(A.Now);

    [Fact]
    public void An_assignment_becomes_an_Assignment_with_primitives_and_a_new_message_id()
    {
        var mapped = Assert.IsType<Assignment>(TodosIntegrationEvents.From(new ItemAssigned(ListId, ItemId, Door, Ana, DueDate.From(new DateOnly(2027, 3, 4)), At)));

        Assert.Equal(new Assignment(mapped.Id, A.Now, ListId.Value, ItemId.Value, "Door", "ana", new DateOnly(2027, 3, 4)), mapped);
        Assert.NotEqual(Guid.Empty, mapped.Id);
        Assert.NotEqual(ItemId.Value, mapped.Id);
    }

    [Fact]
    public void An_assignment_without_a_due_date_has_none()
    {
        var mapped = Assert.IsType<Assignment>(TodosIntegrationEvents.From(new ItemAssigned(ListId, ItemId, Door, Ana, null, At)));

        Assert.Null(mapped.DueDate);
    }

    [Fact]
    public void A_completion_becomes_a_Completion()
    {
        var mapped = Assert.IsType<Completion>(TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, Door, null, CreatedAt.From(At.Value), At)));

        Assert.Equal(new Completion(mapped.Id, A.Now, ListId.Value, ItemId.Value, "Door", null), mapped);
        Assert.Equal("ana", Assert.IsType<Completion>(TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, Door, Ana, CreatedAt.From(At.Value), At))).Assignee);
    }

    [Fact]
    public void Two_events_get_two_message_ids()
    {
        var first = TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, Door, null, CreatedAt.From(At.Value), At));
        var second = TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, Door, null, CreatedAt.From(At.Value), At));

        Assert.NotEqual(first!.Id, second!.Id);
    }

    [Fact]
    public void The_events_of_an_item_are_ordered_by_the_item_and_the_key_stays_out_of_the_payload()
    {
        IIntegrationEvent assigned = TodosIntegrationEvents.From(new ItemAssigned(ListId, ItemId, Door, Ana, null, At))!;
        IIntegrationEvent completed = TodosIntegrationEvents.From(new ItemCompleted(ListId, ItemId, Door, null, CreatedAt.From(At.Value), At))!;

        Assert.Equal(ItemId.Value.ToString(), assigned.OrderingKey);
        Assert.Equal(ItemId.Value.ToString(), completed.OrderingKey);
        Assert.DoesNotContain("OrderingKey", OutboxMessage.From(assigned).Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Another_domain_event_stays_inside_the_module()
    {
        Assert.Null(TodosIntegrationEvents.From(new Unpublished()));
    }

    private sealed record Unpublished : IDomainEvent;
}
