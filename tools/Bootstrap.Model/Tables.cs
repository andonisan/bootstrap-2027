namespace Bootstrap.Model;

/// <summary>The tables of each module assembly, by DbContext and entity type: what a write in the code turns into.</summary>
internal sealed class Tables(IReadOnlyDictionary<string, IReadOnlyDictionary<(string Context, string Entity), string>> byAssembly)
{
    public IEnumerable<(string Context, string Entity, string Table)> All => byAssembly.Values
        .SelectMany(tables => tables.Select(pair => (pair.Key.Context, pair.Key.Entity, pair.Value)));

    /// <summary>The table of an entity in a DbContext, both by full type name: <c>db.Notifications.Add(...)</c>.</summary>
    public string? Of(string context, string entity) => All.FirstOrDefault(each => each.Context == context && each.Entity == entity).Table;

    /// <summary>The table an entity created in an assembly goes to, if that assembly maps it: <c>new TodoItem(...)</c> in Todos.</summary>
    public string? Created(string assembly, string entity) =>
        byAssembly.TryGetValue(assembly, out var tables) ? tables.FirstOrDefault(pair => pair.Key.Entity == entity).Value : null;
}
