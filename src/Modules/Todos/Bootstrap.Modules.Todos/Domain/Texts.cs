using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Todos.Domain;

/// <summary>The name of a <see cref="TodoList"/>: trimmed, not empty, at most <see cref="MaxLength"/> characters.</summary>
internal readonly record struct ListName : IValueObject<ListName, string>
{
    public const int MaxLength = 100;

    private ListName(string value) => Value = value;

    public string Value { get; }

    public static Result<ListName> Create(string? value) =>
        TextRules.Required(value, MaxLength, TodosErrors.Codes.ListName, "list name").Then<string, ListName>(text => new ListName(text));

    static ListName IValueObject<ListName, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

/// <summary>The title of an <see cref="Item"/>: trimmed, not empty, at most <see cref="MaxLength"/> characters.</summary>
internal readonly record struct Title : IValueObject<Title, string>
{
    public const int MaxLength = 200;

    private Title(string value) => Value = value;

    public string Value { get; }

    public static Result<Title> Create(string? value) =>
        TextRules.Required(value, MaxLength, TodosErrors.Codes.ItemTitle, "item title").Then<string, Title>(text => new Title(text));

    static Title IValueObject<Title, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

/// <summary>The <b>Assignee</b> of an <see cref="Item"/>, a name or a mail address: trimmed, at most <see cref="MaxLength"/> characters.</summary>
internal readonly record struct Assignee : IValueObject<Assignee, string>
{
    public const int MaxLength = 64;

    private Assignee(string value) => Value = value;

    public string Value { get; }

    public static Result<Assignee> Create(string? value) =>
        TextRules.Required(value, MaxLength, TodosErrors.Codes.ItemAssignee, "assignee").Then<string, Assignee>(text => new Assignee(text));

    static Assignee IValueObject<Assignee, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

/// <summary>
/// Who an <see cref="Item"/> goes to: an <see cref="Assignee"/>, or nobody when the text is missing or blank.
/// </summary>
internal readonly record struct AssigneeChoice(Assignee? Assignee) : IValueObject
{
    public static AssigneeChoice Nobody { get; } = new(null);

    public static Result<AssigneeChoice> Create(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Nobody : Domain.Assignee.Create(value).Then<Assignee, AssigneeChoice>(assignee => new AssigneeChoice(assignee));
}

/// <summary>What a new <see cref="Item"/> starts with: its title, and an optional due date and assignee.</summary>
internal readonly record struct ItemDraft(Title Title, DueDate? DueDate, Assignee? Assignee) : IValueObject
{
    public static Result<ItemDraft> Create(string? title, DateOnly? dueDate, string? assignee) =>
        Domain.Title.Create(title).Then(valid => AssigneeChoice.Create(assignee)
            .Then<AssigneeChoice, ItemDraft>(choice => new ItemDraft(valid, Domain.DueDate.From(dueDate), choice.Assignee)));
}

internal static class TextRules
{
    public static Result<string> Required(string? value, int maxLength, string code, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return new Error.Rule(code, $"The {label} is required.");
        return trimmed.Length <= maxLength ? trimmed : new Error.Rule(code, $"The {label} is at most {maxLength} characters long.");
    }
}
