namespace Bootstrap.Model;

internal sealed class Tables(IReadOnlyDictionary<string, IReadOnlyDictionary<(string Context, string Entity), string>> byAssembly)
{
    public IEnumerable<(string Context, string Entity, string Table)> All => byAssembly.Values
        .SelectMany(tables => tables.Select(pair => (pair.Key.Context, pair.Key.Entity, pair.Value)));

    public string? Of(string context, string entity) => All.FirstOrDefault(each => each.Context == context && each.Entity == entity).Table;

    public string? Created(string assembly, string entity) =>
        byAssembly.TryGetValue(assembly, out var tables) ? tables.FirstOrDefault(pair => pair.Key.Entity == entity).Value : null;
}
