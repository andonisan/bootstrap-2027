namespace Bootstrap.Modules.Todos.Features.Lists;

/// <summary>What GetLists answers for each list and CreateList for the new one: counts, not the items.</summary>
internal sealed record ListSummary(Guid Id, string Name, int ItemCount, int DoneCount);
