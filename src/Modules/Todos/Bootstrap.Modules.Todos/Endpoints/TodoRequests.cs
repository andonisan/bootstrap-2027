using System.ComponentModel.DataAnnotations;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Endpoints;

internal sealed record CreateListRequest(
    [property: Required, StringLength(TodoList.NameMaxLength)] string Name);

internal sealed record AddItemRequest(
    [property: Required, StringLength(TodoItem.TitleMaxLength)] string Title,
    DateOnly? DueDate,
    [property: StringLength(TodoItem.AssigneeMaxLength)] string? Assignee);

internal sealed record AssignItemRequest(
    [property: StringLength(TodoItem.AssigneeMaxLength)] string? Assignee);

internal sealed record ScheduleItemRequest(DateOnly? DueDate);
