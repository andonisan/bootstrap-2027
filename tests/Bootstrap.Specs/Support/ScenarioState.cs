namespace Bootstrap.Specs.Support;

/// <summary>What one scenario has made so far, shared by its step classes: the list, its items by title and the last answer.</summary>
public sealed class ScenarioState : IDisposable
{
    private readonly Dictionary<string, Guid> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _people = new(StringComparer.Ordinal);

    private HttpClient? _flagsOff;

    /// <summary>The API the scenario talks to: the server of the run, or the one with its flags off once a step turns them off.</summary>
    public HttpClient Client => _flagsOff ?? Server;

    private HttpClient Server { get; } = Hooks.App.CreateClient();

    /// <summary>From here on, the scenario talks to the server whose due-dates flag is off, on the same database.</summary>
    public void TurnDueDatesOff() => _flagsOff ??= Hooks.App.DueDatesOff.CreateClient();

    public Guid ListId { get; set; }

    public HttpResponseMessage? LastResponse { get; set; }

    /// <summary>When each item was first completed, to compare with what a later completion leaves.</summary>
    public Dictionary<string, DateTimeOffset> FirstCompletion { get; } = new(StringComparer.Ordinal);

    public string ListUrl => $"/api/lists/{ListId}";

    public string ItemUrl(string title) => $"{ListUrl}/items/{Item(title)}";

    public Guid Item(string title) => _items.TryGetValue(title, out var id)
        ? id
        : throw new InvalidOperationException($"The scenario has no item \"{title}\".");

    public void Remember(string title, Guid id) => _items[title] = id;

    public IEnumerable<Guid> Items => _items.Values;

    /// <summary>
    /// The assignee a person's name stands for in this scenario: the name and a suffix of its own, so scenarios
    /// that run at once never read each other's mail.
    /// </summary>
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
