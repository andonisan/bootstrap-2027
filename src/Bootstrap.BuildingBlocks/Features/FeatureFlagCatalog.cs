using System.Text.RegularExpressions;

namespace Bootstrap.BuildingBlocks.Features;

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

    private static string? Refusal(FeatureFlag flag) => KeyRefusal(flag) ?? OwnerRefusal(flag) ?? RemoveByRefusal(flag);

    private static string? KeyRefusal(FeatureFlag flag) =>
        KebabCase().IsMatch(flag.Key) ? null : $"The flag key '{flag.Key}' is not kebab-case.";

    private static string? OwnerRefusal(FeatureFlag flag) =>
        string.IsNullOrWhiteSpace(flag.Description) || string.IsNullOrWhiteSpace(flag.Owner) ? $"The flag '{flag.Key}' needs a description and an owner." : null;

    private static string? RemoveByRefusal(FeatureFlag flag) =>
        flag is { Kind: FlagKind.Release, RemoveBy: null } ? $"The release flag '{flag.Key}' needs a remove-by day." : null;

    public IReadOnlyCollection<FeatureFlag> Flags => _flags.Values;

    public bool Contains(FeatureFlag flag) => _flags.TryGetValue(flag.Key, out var known) && known == flag;

    public FeatureFlag? Find(string key) => _flags.GetValueOrDefault(key);

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex KebabCase();
}
