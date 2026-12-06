using System.Text.Json.Nodes;
using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Flags.Domain;

/// <summary>The <b>State</b> of a stored flag: <b>Off</b>, <b>On</b> for everyone, or on for a <b>Selected</b> <see cref="Audience"/>.</summary>
internal enum FlagState
{
    Off,
    On,
    Selected,
}

/// <summary>
/// The kinds of flag whose state this module keeps, as the catalog in code says. An <b>Ops</b> flag is on or off for
/// everyone; a <b>Permission</b> flag can also be on for a selected audience.
/// </summary>
internal enum StoredKind
{
    Ops,
    Permission,
}

/// <summary>The <b>Roles</b> a flag is on for: the role names the server knows, sorted, each once.</summary>
internal readonly record struct RoleList : IValueObject<RoleList, string>
{
    private RoleList(string value) => Value = value;

    public static RoleList None { get; } = new(string.Empty);

    public string Value { get; }

    public IReadOnlyList<string> Names => Split(Value);

    public static Result<RoleList> Create(IEnumerable<string>? names, IReadOnlySet<string> known)
    {
        var chosen = Distinct(names);
        return chosen.Find(name => !known.Contains(name)) is { } unknown
            ? FlagsErrors.UnknownRole(unknown, known)
            : new RoleList(string.Join(',', chosen));
    }

    static RoleList IValueObject<RoleList, string>.FromStore(string value) => new(value);

    internal static List<string> Distinct(IEnumerable<string>? values) =>
        [.. (values ?? []).Select(value => value.Trim()).Where(value => value.Length > 0).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    internal static string[] Split(string value) => value.Length == 0 ? [] : value.Split(',');
}

/// <summary>
/// The <b>Users</b> a flag is on for, by the opaque id of their session: at most <see cref="MaxCount"/>, each at most
/// <see cref="MaxLength"/> characters of letters, digits and <c>- _ . @ :</c>.
/// </summary>
internal readonly record struct UserList : IValueObject<UserList, string>
{
    public const int MaxCount = 50;
    public const int MaxLength = 64;

    private UserList(string value) => Value = value;

    public static UserList None { get; } = new(string.Empty);

    public string Value { get; }

    public IReadOnlyList<string> Ids => RoleList.Split(Value);

    public static Result<UserList> Create(IEnumerable<string>? ids)
    {
        var chosen = RoleList.Distinct(ids);
        if (chosen.Count > MaxCount)
            return FlagsErrors.TooManyUsers;
        return chosen.Exists(id => id.Length > MaxLength || !id.All(IsIdCharacter))
            ? FlagsErrors.InvalidUser
            : new UserList(string.Join(',', chosen));
    }

    static UserList IValueObject<UserList, string>.FromStore(string value) => new(value);

    private static bool IsIdCharacter(char c) => char.IsAsciiLetterOrDigit(c) || "-_.@:".Contains(c, StringComparison.Ordinal);
}

/// <summary>The <b>Rollout</b>: the share of the other signed-in users a flag is on for, from 0 to 100 percent.</summary>
internal readonly record struct Rollout : IValueObject<Rollout, int>
{
    private Rollout(int value) => Value = value;

    public static Rollout None { get; } = new(0);

    public int Value { get; }

    public static Result<Rollout> Create(int? percent) => percent switch
    {
        null => None,
        >= 0 and <= 100 => new Rollout(percent.Value),
        _ => FlagsErrors.InvalidRollout,
    };

    static Rollout IValueObject<Rollout, int>.FromStore(int value) => new(value);
}

/// <summary>Who a <b>Selected</b> flag is on for: some roles, some users, and a stable share of everyone else signed in.</summary>
internal readonly record struct Audience(RoleList Roles, UserList Users, Rollout Rollout) : IValueObject
{
    public static Audience Nobody { get; } = new(RoleList.None, UserList.None, Rollout.None);

    public bool IsEmpty => Roles.Names.Count == 0 && Users.Ids.Count == 0 && Rollout.Value == 0;
}

/// <summary>
/// What an admin chose for a flag: a <see cref="FlagState"/>, and an <see cref="Audience"/> that only a <b>Selected</b>
/// flag keeps. A selected flag needs someone in its audience.
/// </summary>
internal readonly record struct FlagChoice(FlagState State, Audience Audience) : IValueObject
{
    /// <summary>The choice for a state named as the API names it (<c>Off</c>, <c>On</c>, <c>Selected</c>) and an audience.</summary>
    public static Result<FlagChoice> Create(string? state, Audience audience) => StateOf(state).Then(parsed => Create(parsed, audience));

    /// <summary>A state named as the API names it, apart from its audience, which the handler checks once it has one.</summary>
    public static Result<FlagState> StateOf(string? state) =>
        state is not null && Enum.GetNames<FlagState>().Contains(state, StringComparer.Ordinal) ? Enum.Parse<FlagState>(state) : FlagsErrors.InvalidState;

    public static Result<FlagChoice> Create(FlagState state, Audience audience)
    {
        if (state != FlagState.Selected)
            return new FlagChoice(state, Audience.Nobody);
        return audience.IsEmpty ? FlagsErrors.EmptyAudience : new FlagChoice(state, audience);
    }
}

/// <summary>A flag's state and audience at one moment, as JSON: what the audit keeps on each side of a change.</summary>
internal readonly record struct FlagSnapshot : IValueObject<FlagSnapshot, string>
{
    private FlagSnapshot(string value) => Value = value;

    public string Value { get; }

    public static FlagSnapshot Of(FlagState state, Audience audience) => new(new JsonObject
    {
        ["state"] = state.ToString(),
        ["roles"] = new JsonArray([.. audience.Roles.Names.Select(role => JsonValue.Create(role))]),
        ["users"] = new JsonArray([.. audience.Users.Ids.Select(id => JsonValue.Create(id))]),
        ["percentage"] = audience.Rollout.Value,
    }.ToJsonString());

    static FlagSnapshot IValueObject<FlagSnapshot, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}
