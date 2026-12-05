using System.ComponentModel.DataAnnotations;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Endpoints;

internal sealed record CreateListRequest(
    [property: Required, StringLength(TodoList.NameMaxLength)] string Name);

internal sealed record AddItemRequest(
    [property: Required, StringLength(Item.TitleMaxLength)] string Title,
    DateOnly? DueDate,
    [property: StringLength(Item.AssigneeMaxLength)] string? Assignee);

internal sealed record AssignItemRequest(
    [property: StringLength(Item.AssigneeMaxLength)] string? Assignee);

internal sealed record SetDueDateRequest(DateOnly? DueDate);
