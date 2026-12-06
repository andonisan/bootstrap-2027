using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal sealed record ItemAssigned(ListId ListId, ItemId ItemId, Title Title, Assignee Assignee, DueDate? DueDate, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>An open item became done. <see cref="AddedAt"/> tells how long it took.</summary>
internal sealed record ItemCompleted(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, CreatedAt AddedAt, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>Raised only when the item was done: reopening an open item leaves it as it is and raises nothing.</summary>
internal sealed record ItemReopened(ListId ListId, ItemId ItemId, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>An open item is due today or tomorrow. Raised once per due date, by the due-date job.</summary>
internal sealed record ItemDueSoon(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, DueDate DueDate, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>An open item's due date has passed. Raised once per due date, by the due-date job.</summary>
internal sealed record ItemOverdue(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, DueDate DueDate, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>Raised before <see cref="ItemAssigned"/> when the new item has an assignee. Only the module counts it.</summary>
internal sealed record ItemAdded(ListId ListId, ItemId ItemId, OccurredAt OccurredAt) : IDomainEvent;

/// <summary>Raised by <see cref="TodoList.Create"/>. No integration event follows it: only the module counts it.</summary>
internal sealed record ListCreated(ListId ListId, OccurredAt OccurredAt) : IDomainEvent;
