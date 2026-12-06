namespace Bootstrap.BuildingBlocks.Features;

public sealed record FeatureFlag(string Key, string Description, string Owner, DateOnly? RemoveBy, FlagKind Kind = FlagKind.Release)
{
    public bool HasStoredState => Kind is FlagKind.Ops or FlagKind.Permission;
}

public enum FlagKind
{
    Release,

    Ops,

    Experiment,

    Permission,
}
