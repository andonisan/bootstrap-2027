using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;

namespace Bootstrap.UnitTests.Todos;

public sealed class DueDateNoticeTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(A.Now.UtcDateTime);
    private static readonly OccurredAt At = OccurredAt.From(A.Now);

    private static (TodoList List, Item Item) Due(DateOnly? day, string? assignee = "ana")
    {
        var list = A.List();
        var item = A.AddTo(list, "Pay the rent", day, assignee);
        list.ClearDomainEvents();
        return (list, item);
    }

    private static IDomainEvent[] Notices(TodoList list, OccurredAt? at = null)
    {
        list.NoticeDueDates(at ?? At);
        var raised = list.DomainEvents.ToArray();
        list.ClearDomainEvents();
        return raised;
    }

    [Fact]
    public void An_item_due_tomorrow_is_due_soon_once()
    {
        var (list, item) = Due(Today.AddDays(1));

        Assert.Equal([new ItemDueSoon(list.Id, item.Id, item.Title, item.Assignee, DueDate.From(Today.AddDays(1)), At)], Notices(list));
        Assert.Empty(Notices(list));
        Assert.Equal(DueDate.From(Today.AddDays(1)), item.DueSoonNoticeFor);
        Assert.Null(item.OverdueNoticeFor);
    }

    [Fact]
    public void An_item_due_today_is_due_soon_and_one_due_later_is_not_yet()
    {
        var (today, _) = Due(Today);
        var (later, _) = Due(Today.AddDays(2));

        Assert.IsType<ItemDueSoon>(Assert.Single(Notices(today)));
        Assert.Empty(Notices(later));
    }

    [Fact]
    public void An_item_past_its_due_date_is_overdue_once_even_after_its_due_soon_notice()
    {
        var (list, item) = Due(Today);
        Notices(list);
        var tomorrow = OccurredAt.From(A.Now.AddDays(1));

        Assert.Equal([new ItemOverdue(list.Id, item.Id, item.Title, item.Assignee, DueDate.From(Today), tomorrow)], Notices(list, tomorrow));
        Assert.Empty(Notices(list, tomorrow));
        Assert.Equal(DueDate.From(Today), item.OverdueNoticeFor);
    }

    [Fact]
    public void A_new_due_date_gets_notices_of_its_own()
    {
        var (list, item) = Due(Today);
        Notices(list);

        list.SetItemDueDate(item.Id, DueDate.From(Today.AddDays(1))).OrThrow();

        Assert.IsType<ItemDueSoon>(Assert.Single(Notices(list)));
    }

    [Fact]
    public void A_done_item_or_one_without_a_due_date_gets_no_notice()
    {
        var (done, item) = Due(Today.AddDays(-3));
        done.CompleteItem(item.Id, CompletedAt.From(A.Now)).OrThrow();
        done.ClearDomainEvents();
        var (undated, _) = Due(null);

        Assert.Empty(Notices(done));
        Assert.Empty(Notices(undated));
    }

    [Fact]
    public void Due_dates_compare_by_day()
    {
        Assert.True(DueDate.From(Today) < DueDate.From(Today.AddDays(1)));
        Assert.False(DueDate.From(Today) < DueDate.From(Today));
        Assert.True(DueDate.From(Today.AddDays(1)) > DueDate.From(Today));
        Assert.False(DueDate.From(Today) > DueDate.From(Today));
    }

    [Fact]
    public void The_notices_become_integration_events_ordered_by_the_item()
    {
        var (list, item) = Due(Today);
        var soon = Assert.IsType<DueSoonNotice>(TodosIntegrationEvents.From(Notices(list).Single()));
        var overdue = Assert.IsType<OverdueNotice>(TodosIntegrationEvents.From(Notices(list, OccurredAt.From(A.Now.AddDays(1))).Single()));

        Assert.Equal(new DueSoonNotice(soon.Id, A.Now, list.Id.Value, item.Id.Value, "Pay the rent", "ana", Today), soon);
        Assert.Equal(new OverdueNotice(overdue.Id, A.Now.AddDays(1), list.Id.Value, item.Id.Value, "Pay the rent", "ana", Today), overdue);
        Assert.Equal(item.Id.Value.ToString(), ((IIntegrationEvent)soon).OrderingKey);
        Assert.Equal(item.Id.Value.ToString(), ((IIntegrationEvent)overdue).OrderingKey);
        Assert.Null(Assert.IsType<DueSoonNotice>(TodosIntegrationEvents.From(Notices(Due(Today, assignee: null).List).Single())).Assignee);
    }
}
