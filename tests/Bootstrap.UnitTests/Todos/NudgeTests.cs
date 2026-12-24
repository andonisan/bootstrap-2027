using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.UnitTests.Todos;

public sealed class NudgeTests
{
    private static readonly DateOnly Yesterday = DateOnly.FromDateTime(A.Now.UtcDateTime).AddDays(-1);

    private static (TodoList List, Item Item) Due(DateOnly? day)
    {
        var list = A.List();
        var item = A.AddTo(list, "Pay the rent", day, "ana");
        list.ClearDomainEvents();
        return (list, item);
    }

    private static OccurredAt At(double hours) => OccurredAt.From(A.Now.AddHours(hours));

    [Fact]
    public void An_overdue_item_is_nudged()
    {
        var (list, item) = Due(Yesterday);

        Assert.Same(item, list.NudgeItem(item.Id, At(0)).OrThrow());

        Assert.Equal([new ItemNudged(list.Id, item.Id, item.Title, item.Assignee, DueDate.From(Yesterday), At(0))], list.DomainEvents);
    }

    [Fact]
    public void However_many_times_in_a_day_it_is_nudged_once_and_again_the_next_day()
    {
        var (list, item) = Due(Yesterday);

        for (var hour = 0; hour < 14; hour++)
            list.NudgeItem(item.Id, At(hour));

        Assert.Single(list.DomainEvents);
        Assert.Equal(TodosErrors.ItemNudgedToday, A.ErrorOf(list.NudgeItem(item.Id, At(14))));
        list.NudgeItem(item.Id, At(15)).OrThrow();
        Assert.Equal(2, list.DomainEvents.Count);
    }

    [Fact]
    public void An_item_that_is_done_or_due_later_or_never_is_not_nudged()
    {
        var (done, doneItem) = Due(Yesterday);
        done.CompleteItem(doneItem.Id, CompletedAt.From(A.Now)).OrThrow();
        done.ClearDomainEvents();
        var (today, todayItem) = Due(Yesterday.AddDays(1));
        var (never, neverItem) = Due(null);

        Assert.Equal(TodosErrors.ItemNotOverdue, A.ErrorOf(done.NudgeItem(doneItem.Id, At(0))));
        Assert.Equal(TodosErrors.ItemNotOverdue, A.ErrorOf(today.NudgeItem(todayItem.Id, At(0))));
        Assert.Equal(TodosErrors.ItemNotOverdue, A.ErrorOf(never.NudgeItem(neverItem.Id, At(0))));
        Assert.Empty(done.DomainEvents);
    }

    [Fact]
    public void What_it_answers_says_what_to_do()
    {
        Assert.Equal("Only an overdue item can be nudged.", TodosErrors.ItemNotOverdue.Message);
        Assert.Equal("This item was nudged today. Try again tomorrow.", TodosErrors.ItemNudgedToday.Message);
    }

    [Fact]
    public void An_item_the_list_does_not_have_is_not_found() =>
        Assert.Equal(TodosErrors.ItemNotFound, A.ErrorOf(A.List().NudgeItem(ItemId.New(A.Created), At(0))));

    [Fact]
    public void A_nudge_reaches_the_other_modules_with_what_the_mail_needs()
    {
        var (list, item) = Due(Yesterday);
        list.NudgeItem(item.Id, At(0)).OrThrow();

        var nudge = Assert.IsType<Nudge>(TodosIntegrationEvents.From(list.DomainEvents.Single()));

        Assert.Equal(new Nudge(nudge.Id, A.Now, list.Id.Value, item.Id.Value, "Pay the rent", "ana", Yesterday), nudge);
    }
}
