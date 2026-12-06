using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// The gate: off for a flag outside the catalog, off when the kill switch <c>FeatureFlags:ForceOff:&lt;key&gt;</c> is
/// true, and otherwise the state Microsoft.FeatureManagement reads through its <see cref="IFeatureDefinitionProvider"/>
/// (the <c>FeatureManagement</c> section of configuration, or the Flags module's settings in SQL Server for the ops and
/// permission flags). A state that cannot be read is off.
/// </summary>
internal sealed partial class FlagGate(FeatureFlagCatalog catalog, IFeatureManager features, IConfiguration configuration, ILogger<FlagGate> logger) : IFlagGate
{
    public const string ForceOffSection = KillSwitch.Section;

    public async ValueTask<bool> IsOnAsync(FeatureFlag flag, CancellationToken cancellationToken)
    {
        if (!catalog.Contains(flag) || KillSwitch.IsOn(configuration, flag))
            return false;
        try
        {
            return await features.IsEnabledAsync(flag.Key, cancellationToken);
        }
        catch (Exception exception) when (exception is FeatureManagementException or InvalidOperationException or FormatException)
        {
            LogUnreadable(logger, exception, flag.Key);
            return false;
        }
    }

    public async ValueTask<IReadOnlyList<string>> OnAsync(CancellationToken cancellationToken)
    {
        var on = new List<string>();
        foreach (var flag in catalog.Flags.OrderBy(flag => flag.Key, StringComparer.Ordinal))
        {
            if (await IsOnAsync(flag, cancellationToken))
                on.Add(flag.Key);
        }
        return on;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "The state of the flag {Flag} could not be read; it is off")]
    private static partial void LogUnreadable(ILogger logger, Exception exception, string flag);
}
