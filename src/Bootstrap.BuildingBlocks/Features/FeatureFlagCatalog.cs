using System.Text.RegularExpressions;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// Every flag the modules declare, checked once when the app starts: a key in kebab-case, unique, with a description
/// and an owner, and a remove-by day when it is a release flag. A flag outside the catalog is never on.
/// </summary>
public sealed partial class FeatureFlagCatalog
{
    private readonly Dictionary<string, FeatureFlag> _flags;

    public FeatureFlagCatalog(IEnumerable<FeatureFlag> flags)
    {
        ArgumentNullException.ThrowIfNull(flags);
        _flags = new Dictionary<string, FeatureFlag>(StringComparer.Ordinal);
        foreach (var flag in flags)
        {
            if (Refusal(flag) is { } refusal)
                throw new ArgumentException(refusal, nameof(flags));
            if (!_flags.TryAdd(flag.Key, flag))
                throw new ArgumentException($"The flag '{flag.Key}' is declared twice.", nameof(flags));
        }
    }

    /// <summary>What is wrong with a flag on its own, or null when nothing is.</summary>
    private static string? Refusal(FeatureFlag flag)
    {
        if (!KebabCase().IsMatch(flag.Key))
            return $"The flag key '{flag.Key}' is not kebab-case.";
        if (string.IsNullOrWhiteSpace(flag.Description) || string.IsNullOrWhiteSpace(flag.Owner))
            return $"The flag '{flag.Key}' needs a description and an owner.";
        return flag is { Kind: FlagKind.Release, RemoveBy: null } ? $"The release flag '{flag.Key}' needs a remove-by day." : null;
    }

    public IReadOnlyCollection<FeatureFlag> Flags => _flags.Values;

    public bool Contains(FeatureFlag flag) => _flags.TryGetValue(flag.Key, out var known) && known == flag;

    /// <summary>The flag with this key, or null when the catalog has none.</summary>
    public FeatureFlag? Find(string key) => _flags.GetValueOrDefault(key);

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KebabCase();
}
