using System.ComponentModel.DataAnnotations;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Endpoints;

internal sealed record CreateListRequest(
    [property: Required, StringLength(ListName.MaxLength)] string Name);

internal sealed record AddItemRequest(
    [property: Required, StringLength(Title.MaxLength)] string Title,
    DateOnly? DueDate,
    [property: StringLength(Assignee.MaxLength)] string? Assignee);

internal sealed record AssignItemRequest(
    [property: StringLength(Assignee.MaxLength)] string? Assignee);

internal sealed record SetDueDateRequest(DateOnly? DueDate);
