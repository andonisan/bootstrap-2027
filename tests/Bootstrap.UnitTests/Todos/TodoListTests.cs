using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodoListTests
{
    [Fact]
    public void A_list_keeps_its_trimmed_name_and_when_it_was_created()
    {
        var list = A.List("  Groceries ");

        Assert.Equal("Groceries", list.Name.Value);
        Assert.Equal(A.Now, list.CreatedAt.Value);
        Assert.NotEqual(Guid.Empty, list.Id.Value);
        Assert.Empty(list.Items);
    }

    [Fact]
    public void An_added_item_belongs_to_the_list_and_is_open()
    {
        var list = A.List();

        var item = A.AddTo(list, " Fix the door ", new DateOnly(2027, 3, 4), " user-1 ");

        Assert.Equal(list.Id, item.ListId);
        Assert.Equal("Fix the door", item.Title.Value);
        Assert.Equal("user-1", item.Assignee?.Value);
        Assert.Equal(new DateOnly(2027, 3, 4), item.DueDate?.Value);
        Assert.Equal(A.Now, item.CreatedAt.Value);
        Assert.Equal(ItemState.Open, item.State);
        Assert.Null(item.CompletedAt);
        Assert.Same(item, list.FindItem(item.Id));
        Assert.NotEqual(list.Id.Value, item.Id.Value);
    }

    [Fact]
    public void A_list_is_full_at_its_maximum()
    {
        var list = A.List();
        for (var i = 0; i < TodoList.MaxItems - 1; i++)
            A.AddTo(list, $"Item {i}");
        A.AddTo(list, "The last one that fits");

        var error = A.ErrorOf(list.AddItem(A.Draft("One more"), A.Created));

        Assert.Equal(new Error.Rule(new RuleCode("list.full"), "A list holds at most 200 items."), error);
        Assert.Equal(TodoList.MaxItems, list.Items.Count);
    }

    [Fact]
    public void An_unknown_item_is_not_found_and_nothing_changes()
    {
        var list = A.List();
        var unknown = ItemId.From(Guid.NewGuid());

        Assert.Null(list.FindItem(unknown));
        Assert.Equal(TodosErrors.ItemNotFound, A.ErrorOf(list.CompleteItem(unknown, CompletedAt.From(A.Now))));
        Assert.Equal(TodosErrors.ItemNotFound, A.ErrorOf(list.ReopenItem(unknown, OccurredAt.From(A.Now))));
        Assert.Equal(TodosErrors.ItemNotFound, A.ErrorOf(list.AssignItem(unknown, A.Choice("ana"), OccurredAt.From(A.Now))));
        Assert.Equal(TodosErrors.ItemNotFound, A.ErrorOf(list.SetItemDueDate(unknown, null)));
        Assert.IsType<ListCreated>(Assert.Single(list.DomainEvents));
    }

    [Fact]
    public void The_errors_have_their_kind_code_and_message()
    {
        Assert.Equal(new Error.NotFound("list.not_found", "The list does not exist."), TodosErrors.ListNotFound);
        Assert.Equal(new Error.NotFound("item.not_found", "The item does not exist."), TodosErrors.ItemNotFound);
        Assert.Equal(new Error.Conflict("list.changed", "The list changed while this request was changing it. Read it again and retry."), TodosErrors.ListChanged);
    }
}
