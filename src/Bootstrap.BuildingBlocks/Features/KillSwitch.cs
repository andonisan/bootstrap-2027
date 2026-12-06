using Microsoft.Extensions.Configuration;

namespace Bootstrap.BuildingBlocks.Features;

public static class KillSwitch
{
    public const string Section = "FeatureFlags:ForceOff";

    public static bool IsOn(IConfiguration configuration, FeatureFlag flag)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(flag);
        return configuration.GetValue($"{Section}:{flag.Key}", defaultValue: false);
    }
}
