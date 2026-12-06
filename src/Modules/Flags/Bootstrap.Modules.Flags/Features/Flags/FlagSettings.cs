using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Flags.Domain;
using Bootstrap.Modules.Flags.Persistence;
using Bootstrap.Modules.Flags.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.Modules.Flags.Features.Flags;

/// <summary>What the two use cases share: a setting read with its version, and the view of a flag for this caller.</summary>
internal static class FlagSettings
{
    /// <summary>The settings, untracked, with the version of each.</summary>
    public static async Task<Dictionary<string, (FlagSetting Setting, byte[] Version)>> ReadAllAsync(this FlagsDbContext db, CancellationToken cancellationToken) =>
        (await db.Settings.AsNoTracking()
            .Select(setting => new { Setting = setting, Version = EF.Property<byte[]>(setting, FlagSettingConfiguration.Version) })
            .ToListAsync(cancellationToken))
        .ToDictionary(read => read.Setting.Key.Value, read => (read.Setting, read.Version), StringComparer.Ordinal);

    /// <summary>The flag's view, with its setting as it is in the database now.</summary>
    public static async Task<FlagView> ViewAsync(this FlagsDbContext db, FeatureFlag flag, IFlagGate gate, IConfiguration configuration, CancellationToken cancellationToken)
    {
        var key = FlagKey.Create(flag.Key).OrThrow();
        var read = await db.Settings.AsNoTracking()
            .Where(setting => setting.Key == key)
            .Select(setting => new { Setting = setting, Version = EF.Property<byte[]>(setting, FlagSettingConfiguration.Version) })
            .FirstOrDefaultAsync(cancellationToken);
        return FlagView.Of(flag, read?.Setting, read?.Version, KillSwitch.IsOn(configuration, flag), await gate.IsOnAsync(flag, cancellationToken));
    }

    /// <summary>
    /// Loads the setting with the version the admin read as the one to save against, changes it and saves it. A change
    /// saved since that version makes this one a conflict, whether it shows now or when SQL Server checks the rowversion.
    /// </summary>
    public static async Task<Result<FlagSetting>> ChangeAsync(
        this FlagsDbContext db, FlagKey key, byte[] read, Func<FlagSetting, Result<FlagSetting>> change, CancellationToken cancellationToken)
    {
        if (await db.Settings.FirstOrDefaultAsync(setting => setting.Key == key, cancellationToken) is not { } setting)
            return FlagsErrors.NotFound;
        var version = db.Entry(setting).Property<byte[]>(FlagSettingConfiguration.Version);
        if (!version.CurrentValue.AsSpan().SequenceEqual(read))
            return FlagsErrors.Changed;
        version.OriginalValue = read;
        return await change(setting).ThenAsync(changed => db.SaveAsync(changed, FlagsErrors.Changed, cancellationToken));
    }
}
