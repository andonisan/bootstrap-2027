using System.Text.Json.Nodes;
using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Flags.Domain;

internal enum FlagState
{
    Off,
    On,
    Selected,
}

internal enum StoredKind
{
    Ops,
    Permission,
}

internal readonly record struct RoleList : IValueObject<RoleList, string>
{
    private RoleList(string value) => Value = value;

    public static RoleList None => new(string.Empty);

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

internal readonly record struct UserList : IValueObject<UserList, string>
{
    public const int MaxCount = 50;
    public const int MaxLength = 64;

    private UserList(string value) => Value = value;

    public static UserList None => new(string.Empty);

    public string Value { get; }

    public IReadOnlyList<string> Ids => RoleList.Split(Value);

    public static Result<UserList> Create(IEnumerable<string>? ids)
    {
        var chosen = RoleList.Distinct(ids);
        if (chosen.Count > MaxCount)
            return FlagsErrors.TooManyUsers;
        return chosen.Exists(id => !IsOpaqueId(id))
            ? FlagsErrors.InvalidUser
            : new UserList(string.Join(',', chosen));
    }

    static UserList IValueObject<UserList, string>.FromStore(string value) => new(value);

    private static bool IsOpaqueId(string id) => id.Length <= MaxLength && id.Any(char.IsAsciiDigit) && id.All(IsIdCharacter);

    private static bool IsIdCharacter(char c) => char.IsAsciiLetterOrDigit(c) || "-_.:".Contains(c, StringComparison.Ordinal);
}

internal readonly record struct Rollout : IValueObject<Rollout, int>
{
    private Rollout(int value) => Value = value;

    public static Rollout None => new(0);

    public int Value { get; }

    public static Result<Rollout> Create(int? percent) => percent switch
    {
        null => None,
        >= 0 and <= 100 => new Rollout(percent.Value),
        _ => FlagsErrors.InvalidRollout,
    };

    static Rollout IValueObject<Rollout, int>.FromStore(int value) => new(value);
}

internal readonly record struct Audience(RoleList Roles, UserList Users, Rollout Rollout) : IValueObject
{
    public static Audience Nobody => new(RoleList.None, UserList.None, Rollout.None);

    public bool IsEmpty => Roles.Names.Count == 0 && Users.Ids.Count == 0 && Rollout.Value == 0;
}

internal readonly record struct FlagChoice(FlagState State, Audience Audience) : IValueObject
{
    public static Result<FlagChoice> Create(string? state, Audience audience) => StateOf(state).Then(parsed => Create(parsed, audience));

    public static Result<FlagState> StateOf(string? state) =>
        state is not null && Enum.GetNames<FlagState>().Contains(state, StringComparer.Ordinal) ? Enum.Parse<FlagState>(state) : FlagsErrors.InvalidState;

    public static Result<FlagChoice> Create(FlagState state, Audience audience)
    {
        if (state != FlagState.Selected)
            return new FlagChoice(state, Audience.Nobody);
        return audience.IsEmpty ? FlagsErrors.EmptyAudience : new FlagChoice(state, audience);
    }
}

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
