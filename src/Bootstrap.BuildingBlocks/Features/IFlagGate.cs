namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// The one place that says whether a flag is on. Endpoints (<see cref="FeatureFlagExtensions.RequireFlag{TBuilder}"/>)
/// and <c>GET /api/features</c> ask it; nothing else reads the state. Where the state comes from is behind it.
/// </summary>
public interface IFlagGate
{
    /// <summary>Whether the flag is on for the request being served. Off when anything goes wrong.</summary>
    ValueTask<bool> IsOnAsync(FeatureFlag flag, CancellationToken cancellationToken);

    /// <summary>The keys of the catalog's flags that are on for the request being served, in order.</summary>
    ValueTask<IReadOnlyList<string>> OnAsync(CancellationToken cancellationToken);
}
