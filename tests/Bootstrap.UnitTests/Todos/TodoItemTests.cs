using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodoItemTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 3, 1);

    private static TodoItem NewItem(DateOnly? dueDate = null) =>
        TodoList.Create("Home", Now).AddItem("Fix the door", dueDate, null, Now);

    [Fact]
    public void Completing_an_item_records_when_and_completing_again_keeps_the_first_time()
    {
        var item = NewItem();

        item.Complete(Now);
        item.Complete(Now.AddHours(1));

        Assert.True(item.IsDone);
        Assert.Equal(Now, item.CompletedAt);
    }

    [Fact]
    public void Reopening_an_item_clears_its_completion()
    {
        var item = NewItem();
        item.Complete(Now);

        item.Reopen();

        Assert.False(item.IsDone);
        Assert.Null(item.CompletedAt);
    }

    [Theory]
    [InlineData(" user-2 ", "user-2")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Assigning_normalises_the_assignee(string? assignee, string? expected)
    {
        var item = NewItem();

        item.AssignTo(assignee, Now);

        Assert.Equal(expected, item.Assignee);
    }

    [Fact]
    public void An_assignee_has_a_maximum_length()
    {
        var item = NewItem();

        var error = Assert.Throws<DomainRuleException>(() => item.AssignTo(new string('u', TodoItem.AssigneeMaxLength + 1), Now));

        Assert.Equal("item.assignee", error.Rule);
    }

    [Fact]
    public void An_item_needs_a_title()
    {
        var list = TodoList.Create("Home", Now);

        var error = Assert.Throws<DomainRuleException>(() => list.AddItem(" ", null, null, Now));

        Assert.Equal("item.title", error.Rule);
    }

    [Fact]
    public void Scheduling_changes_the_due_date()
    {
        var item = NewItem(Today);

        item.Schedule(null);

        Assert.Null(item.DueDate);
    }

    [Theory]
    [InlineData(-1, false, true)]
    [InlineData(-1, true, false)]
    [InlineData(0, false, false)]
    [InlineData(1, false, false)]
    public void An_open_item_past_its_due_date_is_overdue(int daysFromToday, bool done, bool overdue)
    {
        var item = NewItem(Today.AddDays(daysFromToday));
        if (done)
            item.Complete(Now);

        Assert.Equal(overdue, item.IsOverdue(Today));
    }

    [Fact]
    public void An_item_without_a_due_date_is_never_overdue()
    {
        Assert.False(NewItem().IsOverdue(Today));
    }
}
