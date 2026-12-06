namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// A flag of the catalog: a piece of the app whose state can change without a deploy. Its <see cref="Kind"/> says why it
/// exists, how long it should live and where its state is kept. A <see cref="FlagKind.Release"/> flag is temporary: when
/// the piece is done for good, its code stops asking for the flag and the flag is deleted, before <see cref="RemoveBy"/>,
/// which it must have. The other kinds may live longer, and may have a remove-by day too.
/// </summary>
public sealed record FeatureFlag(string Key, string Description, string Owner, DateOnly? RemoveBy, FlagKind Kind = FlagKind.Release)
{
    /// <summary>Whether the state lives in the database, changed from the admin screen, instead of in configuration.</summary>
    public bool HasStoredState => Kind is FlagKind.Ops or FlagKind.Permission;
}

/// <summary>
/// Why a flag exists, after Pete Hodgson's categories of toggles (https://martinfowler.com/articles/feature-toggles.html).
/// The kind decides where its state lives and which states it can take.
/// </summary>
public enum FlagKind
{
    /// <summary>Unfinished work merged turned off. Short-lived, with a remove-by day; the state is in configuration, set per deploy.</summary>
    Release,

    /// <summary>An operator's switch on how the system behaves, such as turning off something expensive. On or off for everyone, from the admin screen.</summary>
    Ops,

    /// <summary>An A/B test. Its state is in configuration, where Microsoft.FeatureManagement's allocations and variants live.</summary>
    Experiment,

    /// <summary>A piece some users get and others do not: off, on, or on for a selected audience, from the admin screen.</summary>
    Permission,
}
