using Microsoft.Extensions.Configuration;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// The kill switch of a flag, <c>FeatureFlags:ForceOff:&lt;key&gt; = true</c> in configuration: it turns the flag off
/// whatever its state says and wherever that state is kept, so an operator can turn a flag off without the admin
/// screen, the database or a sign-in.
/// </summary>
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
