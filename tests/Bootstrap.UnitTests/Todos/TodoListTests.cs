using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

public sealed class TodoListTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_list_keeps_its_trimmed_name()
    {
        var list = TodoList.Create("  Groceries ", Now);

        Assert.Equal("Groceries", list.Name);
        Assert.Equal(Now, list.CreatedAt);
        Assert.Empty(list.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_list_needs_a_name(string name)
    {
        var error = Assert.Throws<DomainRuleException>(() => TodoList.Create(name, Now));

        Assert.Equal("list.name", error.Rule);
    }

    [Fact]
    public void A_list_name_has_a_maximum_length()
    {
        var error = Assert.Throws<DomainRuleException>(() => TodoList.Create(new string('a', TodoList.NameMaxLength + 1), Now));

        Assert.Equal("list.name", error.Rule);
    }

    [Fact]
    public void An_added_item_belongs_to_the_list_and_is_open()
    {
        var list = TodoList.Create("Home", Now);

        var item = list.AddItem(" Fix the door ", new DateOnly(2027, 3, 4), " user-1 ", Now);

        Assert.Equal(list.Id, item.ListId);
        Assert.Equal("Fix the door", item.Title);
        Assert.Equal("user-1", item.Assignee);
        Assert.False(item.IsDone);
        Assert.Same(item, list.FindItem(item.Id));
    }

    [Fact]
    public void A_list_is_full_at_its_maximum()
    {
        var list = TodoList.Create("Home", Now);
        for (var i = 0; i < TodoList.MaxItems; i++)
            list.AddItem($"Item {i}", null, null, Now);

        var error = Assert.Throws<DomainRuleException>(() => list.AddItem("One more", null, null, Now));

        Assert.Equal("list.full", error.Rule);
    }

    [Fact]
    public void An_unknown_item_is_not_found()
    {
        var list = TodoList.Create("Home", Now);

        Assert.Null(list.FindItem(Guid.NewGuid()));
    }
}
