using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Todos.Domain;

internal static class TodosErrors
{
    public static class Codes
    {
        public const string ListName = "list.name";
        public const string ListFull = "list.full";
        public const string ListNotFound = "list.not_found";
        public const string ListChanged = "list.changed";
        public const string ItemTitle = "item.title";
        public const string ItemAssignee = "item.assignee";
        public const string ItemNotFound = "item.not_found";
        public const string ItemNotOverdue = "item.not_overdue";
        public const string ItemNudgedToday = "item.nudged_today";
    }

    public static class Rules
    {
        public static readonly RuleCode ListName = new(Codes.ListName);
        public static readonly RuleCode ListFull = new(Codes.ListFull);
        public static readonly RuleCode ItemTitle = new(Codes.ItemTitle);
        public static readonly RuleCode ItemAssignee = new(Codes.ItemAssignee);
        public static readonly RuleCode ItemNotOverdue = new(Codes.ItemNotOverdue);
        public static readonly RuleCode ItemNudgedToday = new(Codes.ItemNudgedToday);
    }

    public static Error ListNotFound => new Error.NotFound(Codes.ListNotFound, "The list does not exist.");

    public static Error ItemNotFound => new Error.NotFound(Codes.ItemNotFound, "The item does not exist.");

    public static Error ItemNotOverdue => new Error.Rule(Rules.ItemNotOverdue, "Only an overdue item can be nudged.");

    public static Error ItemNudgedToday => new Error.Rule(Rules.ItemNudgedToday, "This item was nudged today. Try again tomorrow.");

    public static Error ListFull => new Error.Rule(Rules.ListFull, $"A list holds at most {TodoList.MaxItems} items.");

    public static Error ListChanged => new Error.Conflict(Codes.ListChanged, "The list changed while this request was changing it. Read it again and retry.");
}
