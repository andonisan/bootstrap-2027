namespace Bootstrap.Specs.Support;

// The API's answers as a client reads them: the specifications see the server only through HTTP.

public sealed record ListSummary(Guid Id, string Name, int ItemCount, int DoneCount);

public sealed record ListDetails(Guid Id, string Name, ItemView[] Items);

public sealed record ItemView(Guid Id, string Title, DateOnly? DueDate, string? Assignee, bool IsDone, DateTimeOffset? CompletedAt, bool IsOverdue);

public sealed record Problem(string? Type, string? Title, Dictionary<string, string[]>? Errors);
