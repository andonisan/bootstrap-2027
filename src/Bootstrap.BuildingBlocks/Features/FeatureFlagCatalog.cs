using System.Text.RegularExpressions;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// Every flag the modules declare, checked once when the app starts: a key in kebab-case, unique, with a description
/// and an owner. A flag outside the catalog is never on.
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
            if (!KebabCase().IsMatch(flag.Key))
                throw new ArgumentException($"The flag key '{flag.Key}' is not kebab-case.", nameof(flags));
            if (string.IsNullOrWhiteSpace(flag.Description) || string.IsNullOrWhiteSpace(flag.Owner))
                throw new ArgumentException($"The flag '{flag.Key}' needs a description and an owner.", nameof(flags));
            if (!_flags.TryAdd(flag.Key, flag))
                throw new ArgumentException($"The flag '{flag.Key}' is declared twice.", nameof(flags));
        }
    }

    public IReadOnlyCollection<FeatureFlag> Flags => _flags.Values;

    public bool Contains(FeatureFlag flag) => _flags.TryGetValue(flag.Key, out var known) && known == flag;

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KebabCase();
}
