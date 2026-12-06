using System.Data.Common;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.FeatureManagement;
using Microsoft.FeatureManagement.FeatureFilters;

namespace Bootstrap.Modules.Flags.Persistence;

internal sealed class StoredFlagDefinitions(FeatureFlagCatalog catalog, FlagStates states, IConfiguration configuration) : IFeatureDefinitionProvider, IDisposable
{
    public const string AlwaysOn = "AlwaysOn";

    public const string Targeting = "Microsoft.Targeting";

    private readonly ConfigurationFeatureDefinitionProvider _configured = new(configuration);

    public async Task<FeatureDefinition?> GetFeatureDefinitionAsync(string featureName)
    {
        var flag = catalog.Find(featureName);
        if (flag is null)
            return null;
        if (!flag.HasStoredState)
            return await _configured.GetFeatureDefinitionAsync(featureName);
        if (FlagKey.Create(featureName) is not FlagKey key)
            return null;
        try
        {
            return Definition(featureName, await states.ReadAsync(key, CancellationToken.None));
        }
        catch (DbException exception)
        {
            throw new InvalidOperationException($"The setting of the flag '{featureName}' could not be read.", exception);
        }
    }

    public async IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync()
    {
        foreach (var flag in catalog.Flags)
        {
            if (await GetFeatureDefinitionAsync(flag.Key) is { } definition)
                yield return definition;
        }
    }

    public void Dispose() => _configured.Dispose();

    internal static FeatureDefinition Definition(string name, StoredState? state) => new()
    {
        Name = name,
        EnabledFor = state?.State switch
        {
            nameof(FlagState.On) => [new FeatureFilterConfiguration { Name = AlwaysOn }],
            nameof(FlagState.Selected) => [new FeatureFilterConfiguration { Name = Targeting, ParametersObject = Audience(state) }],
            _ => [],
        },
    };

    private static TargetingFilterSettings Audience(StoredState state) => new()
    {
        Audience = new Microsoft.FeatureManagement.FeatureFilters.Audience
        {
            Users = [.. state.Users],
            Groups = [.. state.Roles.Select(role => new GroupRollout { Name = role, RolloutPercentage = 100 })],
            DefaultRolloutPercentage = state.Percentage,
        },
    };
}
