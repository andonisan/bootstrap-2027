using System.Globalization;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Flags.Domain;

namespace Bootstrap.Modules.Flags.Features.Flags;

internal sealed record FlagView(
    string Key, string Description, string Owner, string Kind, DateOnly? RemoveBy, string[] States,
    string? State, AudienceView Audience, bool ForcedOff, bool On, string? Version)
{
    private static readonly string[] OpsStates = [nameof(FlagState.Off), nameof(FlagState.On)];
    private static readonly string[] PermissionStates = [nameof(FlagState.Off), nameof(FlagState.On), nameof(FlagState.Selected)];

    public static FlagView Of(FeatureFlag flag, FlagSetting? setting, uint? version, bool forcedOff, bool on) => new(
        flag.Key, flag.Description, flag.Owner, flag.Kind.ToString(), flag.RemoveBy,
        flag.Kind switch
        {
            FlagKind.Ops => OpsStates,
            FlagKind.Permission => PermissionStates,
            _ => [],
        },
        setting?.State.ToString(), AudienceView.Of(setting), forcedOff, on, version is { } read ? FlagVersion.Write(read) : null);
}

internal sealed record AudienceView(string[] Roles, string[] Users, int Percentage)
{
    public static AudienceView Of(FlagSetting? setting) =>
        setting is null ? new([], [], 0) : new([.. setting.Roles.Names], [.. setting.Users.Ids], setting.Rollout.Value);
}

internal static class FlagVersion
{
    public static string Write(uint version) => version.ToString(CultureInfo.InvariantCulture);

    public static Result<uint> Read(string? ifMatch) =>
        ifMatch is ['"', .. var tag, '"'] && uint.TryParse(tag, NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : FlagsErrors.MissingVersion;
}
