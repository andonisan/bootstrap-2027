namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// A flag of the catalog: a piece of the app that can be merged and deployed turned off. The flag is temporary. When
/// the piece is done for good, its code stops asking for the flag and the flag is deleted, before <see cref="RemoveBy"/>.
/// </summary>
public sealed record FeatureFlag(string Key, string Description, string Owner, DateOnly RemoveBy);
