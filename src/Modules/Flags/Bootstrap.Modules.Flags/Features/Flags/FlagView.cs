using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Flags.Domain;

namespace Bootstrap.Modules.Flags.Features.Flags;

/// <summary>
/// A flag as the admin screen shows it: what the catalog says, the states it can take here (none when its state is in
/// configuration), its stored state and audience, whether the kill switch holds it off, whether it is on for the caller,
/// and the <see cref="Version"/> to send back in If-Match.
/// </summary>
internal sealed record FlagView(
    string Key, string Description, string Owner, string Kind, DateOnly? RemoveBy, string[] States,
    string? State, AudienceView Audience, bool ForcedOff, bool On, string? Version)
{
    private static readonly string[] OpsStates = [nameof(FlagState.Off), nameof(FlagState.On)];
    private static readonly string[] PermissionStates = [nameof(FlagState.Off), nameof(FlagState.On), nameof(FlagState.Selected)];

    public static FlagView Of(FeatureFlag flag, FlagSetting? setting, byte[]? version, bool forcedOff, bool on) => new(
        flag.Key, flag.Description, flag.Owner, flag.Kind.ToString(), flag.RemoveBy,
        flag.Kind switch
        {
            FlagKind.Ops => OpsStates,
            FlagKind.Permission => PermissionStates,
            _ => [],
        },
        setting?.State.ToString(), AudienceView.Of(setting), forcedOff, on, version is null ? null : FlagVersion.Write(version));
}

/// <summary>Who a selected flag is on for.</summary>
internal sealed record AudienceView(string[] Roles, string[] Users, int Percentage)
{
    public static AudienceView Of(FlagSetting? setting) =>
        setting is null ? new([], [], 0) : new([.. setting.Roles.Names], [.. setting.Users.Ids], setting.Rollout.Value);
}

/// <summary>
/// The version of a setting as the API writes it, its rowversion in base64, and as If-Match carries it back: a strong
/// entity tag, in quotes (RFC 9110).
/// </summary>
internal static class FlagVersion
{
    public static string Write(byte[] version) => Convert.ToBase64String(version);

    public static Result<byte[]> Read(string? ifMatch)
    {
        if (ifMatch is not ['"', .. var tag, '"'] || tag.Length == 0)
            return FlagsErrors.MissingVersion;
        var bytes = new byte[tag.Length];
        return Convert.TryFromBase64String(tag, bytes, out var written) ? bytes[..written] : FlagsErrors.MissingVersion;
    }
}
