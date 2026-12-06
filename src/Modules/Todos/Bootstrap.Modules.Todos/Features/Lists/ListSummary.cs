namespace Bootstrap.Modules.Todos.Features.Lists;

internal sealed record ListSummary(Guid Id, string Name, int ItemCount, int DoneCount);
