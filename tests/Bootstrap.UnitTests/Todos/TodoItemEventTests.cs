using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodoItemEventTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Due = new(2027, 3, 4);

    private static TodoItem NewItem(string? assignee = null)
    {
        var item = TodoList.Create("Home", Now).AddItem("Fix the door", Due, assignee, Now);
        item.ClearDomainEvents();
        return item;
    }

    [Fact]
    public void An_item_added_with_an_assignee_is_assigned()
    {
        var item = TodoList.Create("Home", Now).AddItem("Fix the door", Due, " ana ", Now);

        var assigned = Assert.IsType<ItemAssigned>(Assert.Single(item.DomainEvents));
        Assert.Equal(new ItemAssigned(item.ListId, item.Id, "Fix the door", "ana", Due, Now), assigned);
    }

    [Fact]
    public void An_item_added_without_an_assignee_raises_nothing()
    {
        Assert.Empty(TodoList.Create("Home", Now).AddItem("Fix the door", null, "  ", Now).DomainEvents);
    }

    [Fact]
    public void Assigning_someone_else_raises_an_assignment_with_the_new_assignee()
    {
        var item = NewItem("ana");

        item.AssignTo("bea", Now.AddHours(1));

        Assert.Equal([new ItemAssigned(item.ListId, item.Id, "Fix the door", "bea", Due, Now.AddHours(1))], item.DomainEvents);
    }

    [Theory]
    [InlineData("ana")]
    [InlineData(" ana ")]
    [InlineData(null)]
    [InlineData("")]
    public void Assigning_the_same_person_again_or_nobody_raises_nothing(string? assignee)
    {
        var item = NewItem("ana");

        item.AssignTo(assignee, Now);

        Assert.Empty(item.DomainEvents);
    }

    [Fact]
    public void Unassigning_clears_the_assignee()
    {
        var item = NewItem("ana");

        item.AssignTo(null, Now);

        Assert.Null(item.Assignee);
    }

    [Fact]
    public void Completing_an_open_item_raises_one_completion_and_completing_it_again_none()
    {
        var item = NewItem("ana");

        item.Complete(Now);
        item.Complete(Now.AddHours(1));

        Assert.Equal([new ItemCompleted(item.ListId, item.Id, "Fix the door", "ana", Now)], item.DomainEvents);
    }

    [Fact]
    public void A_reopened_item_completed_again_raises_a_new_completion()
    {
        var item = NewItem();
        item.Complete(Now);
        item.Reopen();

        item.Complete(Now.AddDays(1));

        Assert.Equal(2, item.DomainEvents.OfType<ItemCompleted>().Count());
        Assert.Equal(Now.AddDays(1), item.CompletedAt);
    }

    [Fact]
    public void Clearing_the_events_empties_them()
    {
        var item = TodoList.Create("Home", Now).AddItem("Fix the door", Due, "ana", Now);

        item.ClearDomainEvents();

        Assert.Empty(item.DomainEvents);
    }
}
