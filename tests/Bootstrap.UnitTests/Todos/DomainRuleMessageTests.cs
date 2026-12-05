using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

public sealed class DomainRuleMessageTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    public static TheoryData<Action, string, string> BrokenRules => new()
    {
        { () => TodoList.Create(" ", Now), "list.name", "The list name is required." },
        { () => TodoList.Create(new string('a', TodoList.NameMaxLength + 1), Now), "list.name", "The list name is at most 100 characters long." },
        { () => TodoList.Create("Home", Now).AddItem("", null, null, Now), "item.title", "The item title is required." },
        { () => TodoList.Create("Home", Now).AddItem(new string('t', TodoItem.TitleMaxLength + 1), null, null, Now), "item.title", "The item title is at most 200 characters long." },
        { () => TodoList.Create("Home", Now).AddItem("Door", null, new string('u', TodoItem.AssigneeMaxLength + 1), Now), "item.assignee", "The assignee is at most 64 characters long." },
        { () => TodoList.Create("Home", Now).AddItem("Door", null, null, Now).AssignTo(new string('u', TodoItem.AssigneeMaxLength + 1), Now), "item.assignee", "The assignee is at most 64 characters long." },
    };

    [Theory]
    [MemberData(nameof(BrokenRules))]
    public void A_broken_rule_names_itself_and_says_what_is_wrong(Action breakIt, string rule, string message)
    {
        var error = Assert.Throws<DomainRuleException>(breakIt);

        Assert.Equal(rule, error.Rule);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void A_full_list_says_how_many_items_it_holds()
    {
        var list = TodoList.Create("Home", Now);
        for (var i = 0; i < TodoList.MaxItems; i++)
            list.AddItem($"Item {i}", null, null, Now);

        var error = Assert.Throws<DomainRuleException>(() => list.AddItem("One more", null, null, Now));

        Assert.Equal("A list holds at most 200 items.", error.Message);
    }

    [Fact]
    public void Text_of_exactly_the_maximum_length_is_kept()
    {
        var name = new string('a', TodoList.NameMaxLength);

        Assert.Equal(name, TodoList.Create(name, Now).Name);
    }
}
