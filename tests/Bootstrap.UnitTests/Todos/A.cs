using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.UnitTests.Todos;

/// <summary>Lists, items and values for the Todos tests, made through the domain's own factories.</summary>
internal static class A
{
    public static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    public static CreatedAt Created => CreatedAt.From(Now);

    public static TodoList List(string name = "Home") => TodoList.Create(ListName.Create(name).OrThrow(), Created);

    public static ItemDraft Draft(string title = "Fix the door", DateOnly? dueDate = null, string? assignee = null) =>
        ItemDraft.Create(title, dueDate, assignee).OrThrow();

    public static Item AddTo(TodoList list, string title = "Fix the door", DateOnly? dueDate = null, string? assignee = null) =>
        list.AddItem(Draft(title, dueDate, assignee), Created).OrThrow();

    public static AssigneeChoice Choice(string? assignee) => AssigneeChoice.Create(assignee).OrThrow();

    /// <summary>The error of a result that has to be one.</summary>
    public static Error ErrorOf<T>(Result<T> result) => result switch
    {
        T value => throw new Xunit.Sdk.XunitException($"Expected an error, got {value}."),
        Error error => error,
        null => throw new Xunit.Sdk.XunitException("Expected an error, got a default Result."),
    };
}
