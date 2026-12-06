using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Bootstrap.UnitTests.Todos;

public sealed class ItemTests
{
    private static readonly DateOnly Due = new(2027, 3, 1);

    // An item due on 1 March is overdue from the first instant of 2 March, UTC.
    private static readonly DateTimeOffset DuePassed = new(2027, 3, 2, 0, 0, 0, TimeSpan.Zero);

    private readonly TodoList _list = A.List();

    private Item NewItem(DateOnly? dueDate = null) => A.AddTo(_list, dueDate: dueDate);

    [Fact]
    public void Completing_an_item_records_when_and_completing_again_keeps_the_first_time()
    {
        var item = NewItem();

        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        var again = _list.CompleteItem(item.Id, CompletedAt.From(A.Now.AddHours(1))).OrThrow();

        Assert.Same(item, again);
        Assert.Equal(ItemState.Done, item.State);
        Assert.Equal(A.Now, item.CompletedAt?.Value);
    }

    [Fact]
    public void Reopening_an_item_clears_its_completion()
    {
        var item = NewItem();
        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();

        Assert.Same(item, _list.ReopenItem(item.Id, OccurredAt.From(A.Now)).OrThrow());

        Assert.Equal(ItemState.Open, item.State);
        Assert.Null(item.CompletedAt);
    }

    [Theory]
    [InlineData(" user-2 ", "user-2")]
    [InlineData("   ", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Assigning_trims_the_assignee_and_blank_means_nobody(string? assignee, string? expected)
    {
        var item = NewItem();

        _list.AssignItem(item.Id, A.Choice(assignee), OccurredAt.From(A.Now)).OrThrow();

        Assert.Equal(expected, item.Assignee?.Value);
    }

    [Fact]
    public void An_assignee_has_a_maximum_length()
    {
        Assert.Equal(Assignee.MaxLength, A.Choice(new string('u', Assignee.MaxLength)).Assignee?.Value.Length);

        var error = A.ErrorOf(AssigneeChoice.Create(new string('u', Assignee.MaxLength + 1)));

        Assert.Equal(new Error.Rule("item.assignee", "The assignee is at most 64 characters long."), error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void An_item_needs_a_title(string? title)
    {
        var error = A.ErrorOf(ItemDraft.Create(title, null, "ana"));

        Assert.Equal(new Error.Rule("item.title", "The item title is required."), error);
    }

    [Fact]
    public void A_title_has_a_maximum_length_and_one_that_fits_is_kept()
    {
        var fits = new string('t', Title.MaxLength);

        Assert.Equal(fits, A.Draft(fits).Title.Value);
        Assert.Equal(new Error.Rule("item.title", "The item title is at most 200 characters long."), A.ErrorOf(Title.Create(fits + "t")));
    }

    [Fact]
    public void A_draft_with_a_bad_assignee_is_refused_for_the_assignee()
    {
        Assert.Equal("item.assignee", A.ErrorOf(ItemDraft.Create("Door", null, new string('u', Assignee.MaxLength + 1))).Code);
    }

    [Fact]
    public void Setting_the_due_date_changes_it_and_clearing_it_removes_it()
    {
        var item = NewItem(Due);

        _list.SetItemDueDate(item.Id, DueDate.From(Due.AddDays(1))).OrThrow();
        Assert.Equal(Due.AddDays(1), item.DueDate?.Value);

        _list.SetItemDueDate(item.Id, null).OrThrow();
        Assert.Null(item.DueDate);
    }

    [Fact]
    public void An_open_item_is_on_track_until_the_tick_its_due_date_has_passed()
    {
        var item = NewItem(Due);
        var clock = new FakeTimeProvider(DuePassed.AddTicks(-1));

        Assert.Equal(DueStatus.OnTrack, item.DueStatusAt(clock));

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(DueStatus.Overdue, item.DueStatusAt(clock));

        clock.Advance(TimeSpan.FromTicks(1));
        Assert.Equal(DueStatus.Overdue, item.DueStatusAt(clock));
    }

    [Fact]
    public void A_done_item_is_never_overdue()
    {
        var item = NewItem(Due);
        _list.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();

        Assert.Equal(DueStatus.OnTrack, item.DueStatusAt(new FakeTimeProvider(DuePassed.AddDays(30))));
    }

    [Fact]
    public void An_item_without_a_due_date_is_never_overdue()
    {
        Assert.Equal(DueStatus.OnTrack, NewItem().DueStatusAt(new FakeTimeProvider(DuePassed.AddYears(1))));
    }
}
