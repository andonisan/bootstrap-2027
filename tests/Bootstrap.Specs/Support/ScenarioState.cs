namespace Bootstrap.Specs.Support;

public sealed class ScenarioState : IDisposable
{
    private readonly Dictionary<string, Guid> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _people = new(StringComparer.Ordinal);

    private HttpClient? _flagsOff;

    public HttpClient Client => _flagsOff ?? Server;

    private HttpClient Server { get; } = Hooks.App.CreateClient();

    public void TurnDueDatesOff() => _flagsOff ??= Hooks.App.DueDatesOff.CreateClient();

    public Guid ListId { get; set; }

    public HttpResponseMessage? LastResponse { get; set; }

    public Dictionary<string, DateTimeOffset> FirstCompletion { get; } = new(StringComparer.Ordinal);

    public string ListUrl => $"/api/lists/{ListId}";

    public string ItemUrl(string title) => $"{ListUrl}/items/{Item(title)}";

    public Guid Item(string title) => _items.TryGetValue(title, out var id)
        ? id
        : throw new InvalidOperationException($"The scenario has no item \"{title}\".");

    public void Remember(string title, Guid id) => _items[title] = id;

    public IEnumerable<Guid> Items => _items.Values;

    public string Assignee(string name)
    {
        if (!_people.TryGetValue(name, out var assignee))
        {
            assignee = $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}"[..20];
            _people[name] = assignee;
        }
        return assignee;
    }

    public string Address(string name) => $"{Assignee(name)}@bootstrap.test";

    public void Dispose()
    {
        LastResponse?.Dispose();
        _flagsOff?.Dispose();
        Server.Dispose();
    }
}
