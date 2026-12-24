using System.ComponentModel;
using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal sealed record ItemAssigned(ListId ListId, ItemId ItemId, Title Title, Assignee Assignee, DueDate? DueDate, OccurredAt OccurredAt) : IDomainEvent;

[Description("An open item became done. AddedAt tells how long it took.")]
internal sealed record ItemCompleted(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, CreatedAt AddedAt, OccurredAt OccurredAt) : IDomainEvent;

[Description("Raised only when the item was done: reopening an open item leaves it as it is and raises nothing.")]
internal sealed record ItemReopened(ListId ListId, ItemId ItemId, OccurredAt OccurredAt) : IDomainEvent;

[Description("An open item is due today or tomorrow. Raised once per due date, by the due-date job.")]
internal sealed record ItemDueSoon(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, DueDate DueDate, OccurredAt OccurredAt) : IDomainEvent;

[Description("An open item's due date has passed. Raised once per due date, by the due-date job.")]
internal sealed record ItemOverdue(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, DueDate DueDate, OccurredAt OccurredAt) : IDomainEvent;

[Description("Someone nudged the assignee of an overdue item. Raised at most once a day per item.")]
internal sealed record ItemNudged(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, DueDate DueDate, OccurredAt OccurredAt) : IDomainEvent;

[Description("Raised before ItemAssigned when the new item has an assignee. Only the module counts it.")]
internal sealed record ItemAdded(ListId ListId, ItemId ItemId, OccurredAt OccurredAt) : IDomainEvent;

[Description("Raised by TodoList.Create. No integration event follows it: only the module counts it.")]
internal sealed record ListCreated(ListId ListId, OccurredAt OccurredAt) : IDomainEvent;
