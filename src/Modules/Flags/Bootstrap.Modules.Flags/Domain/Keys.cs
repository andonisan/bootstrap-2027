using System.Text.RegularExpressions;
using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Flags.Domain;

/// <summary>The <b>Key</b> of a flag, as the catalog in code names it: kebab-case, at most <see cref="MaxLength"/> characters.</summary>
internal readonly partial record struct FlagKey : IValueObject<FlagKey, string>
{
    public const int MaxLength = 64;

    private FlagKey(string value) => Value = value;

    public string Value { get; }

    public static Result<FlagKey> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength } && KebabCase().IsMatch(value)
            ? new FlagKey(value)
            : FlagsErrors.InvalidKey;

    static FlagKey IValueObject<FlagKey, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KebabCase();
}

/// <summary>The id of a <see cref="FlagChange"/>: a version 7 Guid, ordered by when the change was made.</summary>
internal readonly record struct FlagChangeId : IValueObject<FlagChangeId, Guid>
{
    private FlagChangeId(Guid value) => Value = value;

    public Guid Value { get; }

    public static FlagChangeId New(ChangedAt at) => new(Guid.CreateVersion7(at.Value));

    static FlagChangeId IValueObject<FlagChangeId, Guid>.FromStore(Guid value) => new(value);

    public override string ToString() => Value.ToString();
}

/// <summary>
/// <b>Who</b> changed a flag: the opaque user id of their session, as Keycloak gives it. Never a name or a mail, so the
/// audit holds no personal data beyond what the identity provider can resolve.
/// </summary>
internal readonly record struct ChangedBy : IValueObject<ChangedBy, string>
{
    public const int MaxLength = 128;

    private ChangedBy(string value) => Value = value;

    public string Value { get; }

    public static Result<ChangedBy> Create(string? value) =>
        value is { Length: > 0 and <= MaxLength } && !value.Any(char.IsWhiteSpace) ? new ChangedBy(value) : FlagsErrors.NoCaller;

    static ChangedBy IValueObject<ChangedBy, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

/// <summary>When a flag was changed.</summary>
internal readonly record struct ChangedAt : IValueObject<ChangedAt, DateTimeOffset>
{
    private ChangedAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static ChangedAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    static ChangedAt IValueObject<ChangedAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);
}
