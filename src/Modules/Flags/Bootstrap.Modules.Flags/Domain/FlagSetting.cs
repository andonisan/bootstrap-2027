using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Flags.Domain;

/// <summary>
/// The aggregate: the <b>Setting</b> of one ops or permission flag of the catalog, its state and its audience. Its row
/// carries the concurrency token that an admin's If-Match is checked against, and every change raises
/// <see cref="FlagChanged"/>, which the audit keeps.
/// </summary>
internal sealed class FlagSetting : AggregateRoot
{
    private FlagSetting(FlagKey key, StoredKind kind)
    {
        Key = key;
        Kind = kind;
        State = FlagState.Off;
        Roles = RoleList.None;
        Users = UserList.None;
        Rollout = Rollout.None;
    }

    public FlagKey Key { get; private set; }

    public StoredKind Kind { get; private set; }

    public FlagState State { get; private set; }

    public RoleList Roles { get; private set; }

    public UserList Users { get; private set; }

    public Rollout Rollout { get; private set; }

    public Audience Audience => new(Roles, Users, Rollout);

    /// <summary>A flag of the catalog this module has no setting for yet: off, as every flag starts.</summary>
    public static FlagSetting Register(FlagKey key, StoredKind kind) => new(key, kind);

    /// <summary>The catalog moved the flag to another stored kind. An ops flag cannot stay selected, so it goes off.</summary>
    public void Reclassify(StoredKind kind)
    {
        Kind = kind;
        if (kind == StoredKind.Ops && State == FlagState.Selected)
            Apply(new FlagChoice(FlagState.Off, Audience.Nobody));
    }

    /// <summary>
    /// Sets the state and the audience. Only a permission flag can be selected. A choice equal to what the setting holds
    /// changes nothing and raises nothing.
    /// </summary>
    public Result<FlagSetting> Change(FlagChoice choice, ChangedBy by, ChangedAt at)
    {
        if (choice.State == FlagState.Selected && Kind == StoredKind.Ops)
            return FlagsErrors.NotSelectable;
        var from = FlagSnapshot.Of(State, Audience);
        var to = FlagSnapshot.Of(choice.State, choice.Audience);
        if (from == to)
            return this;
        Apply(choice);
        Raise(new FlagChanged(Key, from, to, by, at));
        return this;
    }

    private void Apply(FlagChoice choice)
    {
        State = choice.State;
        Roles = choice.Audience.Roles;
        Users = choice.Audience.Users;
        Rollout = choice.Audience.Rollout;
    }
}

/// <summary>An admin changed a flag's setting: from what, to what, who and when.</summary>
internal sealed record FlagChanged(FlagKey Key, FlagSnapshot From, FlagSnapshot To, ChangedBy By, ChangedAt At) : IDomainEvent;

/// <summary>
/// A row of the <b>Audit</b>: one <see cref="FlagChanged"/>, kept as it happened. It is written in the same transaction as
/// the change and never updated; it is not event sourcing, the setting's row is still the state.
/// </summary>
internal sealed class FlagChange : AggregateRoot
{
    private FlagChange(FlagChangeId id, FlagKey key, FlagSnapshot from, FlagSnapshot to, ChangedBy by, ChangedAt at)
    {
        Id = id;
        Key = key;
        From = from;
        To = to;
        By = by;
        At = at;
    }

    public FlagChangeId Id { get; private set; }

    public FlagKey Key { get; private set; }

    public FlagSnapshot From { get; private set; }

    public FlagSnapshot To { get; private set; }

    public ChangedBy By { get; private set; }

    public ChangedAt At { get; private set; }

    public static FlagChange Of(FlagChanged change) => new(FlagChangeId.New(change.At), change.Key, change.From, change.To, change.By, change.At);
}
