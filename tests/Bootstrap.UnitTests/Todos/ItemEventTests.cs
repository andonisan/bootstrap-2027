using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

/// <summary>The list raises the events of its items: every change goes through it.</summary>
public sealed class ItemEventTests
{
    private static readonly DateOnly Due = new(2027, 3, 4);
    private static readonly OccurredAt Later = OccurredAt.From(A.Now.AddHours(1));

    private readonly TodoList _list = A.List();

    private Item NewItem(string? assignee = null)
    {
        var item = A.AddTo(_list, "Fix the door", Due, assignee);
        _list.ClearDomainEvents();
        return item;
    }

    [Fact]
    public void An_item_added_with_an_assignee_is_assigned()
    {
        var item = A.AddTo(_list, "Fix the door", Due, " ana ");

        var at = OccurredAt.From(A.Now);
        Assert.Equal<IDomainEvent>(
            [new ListCreated(_list.Id, at), new ItemAdded(_list.Id, item.Id, at), new ItemAssigned(_list.Id, item.Id, item.Title, item.Assignee!.Value, DueDate.From(Due), at)],
            _list.DomainEvents);
        Assert.Equal("ana", item.Assignee.Value.Value);
    }

    [Fact]
    public void An_item_added_without_an_assignee_raises_nothing()
    {
        _list.ClearDomainEvents();

        var item = A.AddTo(_list, "Fix the door", null, "  ");

        Assert.Equal(new ItemAdded(_list.Id, item.Id, OccurredAt.From(A.Now)), Assert.Single(_list.DomainEvents));
    }

    [Fact]
    public void Assigning_someone_else_raises_an_assignment_with_the_new_assignee()
    {
        var item = NewItem("ana");

        _list.AssignItem(item.Id, A.Choice("bea"), Later).OrThrow();

        var assigned = Assert.IsType<ItemAssigned>(Assert.Single(_list.DomainEvents));
        Assert.Equal(new ItemAssigned(_list.Id, item.Id, item.Title, item.Assignee!.Value, DueDate.From(Due), Later), assigned);
        Assert.Equal("bea", assigned.Assignee.Value);
    }

    [Theory]
    [InlineData("ana")]
    [InlineData(" ana ")]
    [InlineData(null)]
    [InlineData("")]
    public void Assigning_the_same_person_again_or_nobody_raises_nothing(string? assignee)
    {
        var item = NewItem("ana");

        _list.AssignItem(item.Id, A.Choice(assignee), Later).OrThrow();

        Assert.Empty(_list.DomainEvents);
    }

    [Fact]
    public void Unassigning_clears_the_assignee()
    {
        var item = NewItem("ana");

        _list.AssignItem(item.Id, AssigneeChoice.Nobody, Later).OrThrow();

        Assert.Null(item.Assignee);
    }

    [Fact]
    public void Completing_an_open_item_raises_one_completion_and_completing_it_again_none()
    {
        var item = NewItem("ana");

        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        _list.CompleteItem(item.Id, CompletedAt.From(A.Now.AddHours(1))).OrThrow();

        var completed = Assert.IsType<ItemCompleted>(Assert.Single(_list.DomainEvents));
        Assert.Equal(new ItemCompleted(_list.Id, item.Id, item.Title, item.Assignee, item.CreatedAt, OccurredAt.From(A.Now)), completed);
        Assert.Equal("ana", completed.Assignee?.Value);
    }

    [Fact]
    public void A_reopened_item_completed_again_raises_a_new_completion()
    {
        var item = NewItem();
        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        _list.ReopenItem(item.Id, Later).OrThrow();

        _list.CompleteItem(item.Id, CompletedAt.From(A.Now.AddDays(1))).OrThrow();

        Assert.Equal(2, _list.DomainEvents.OfType<ItemCompleted>().Count());
        Assert.Equal(A.Now.AddDays(1), item.CompletedAt?.Value);
    }

    [Fact]
    public void Reopening_and_setting_a_due_date_raise_nothing()
    {
        var item = NewItem();

        _list.ReopenItem(item.Id, Later).OrThrow();
        _list.SetItemDueDate(item.Id, null).OrThrow();

        Assert.Empty(_list.DomainEvents);
    }

    [Fact]
    public void Reopening_a_done_item_raises_a_reopening()
    {
        var item = NewItem();
        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        _list.ClearDomainEvents();

        _list.ReopenItem(item.Id, Later).OrThrow();

        Assert.Equal(new ItemReopened(_list.Id, item.Id, Later), Assert.Single(_list.DomainEvents));
    }

    [Fact]
    public void A_new_list_raises_its_creation()
    {
        var list = TodoList.Create(ListName.Create("Home").OrThrow(), CreatedAt.From(A.Now));

        Assert.Equal(new ListCreated(list.Id, OccurredAt.From(A.Now)), Assert.Single(list.DomainEvents));
    }

    [Fact]
    public void Clearing_the_events_empties_them()
    {
        A.AddTo(_list, "Fix the door", Due, "ana");

        _list.ClearDomainEvents();

        Assert.Empty(_list.DomainEvents);
    }
}
