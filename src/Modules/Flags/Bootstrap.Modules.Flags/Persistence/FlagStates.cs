using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Flags.Persistence;

/// <summary>A flag's stored state as the gate reads it, and as HybridCache keeps it between reads.</summary>
internal sealed record StoredState(string State, string[] Roles, string[] Users, int Percentage)
{
    public static StoredState Of(FlagSetting setting) =>
        new(setting.State.ToString(), [.. setting.Roles.Names], [.. setting.Users.Ids], setting.Rollout.Value);
}

/// <summary>
/// The stored state of each flag, read from SQL Server once and kept in HybridCache. A change forgets its flag's entry
/// on the instance that saved it, so the next request there reads the new state. Another instance keeps the old state
/// for at most <see cref="Lifetime"/>: there is no second-level cache or backplane yet.
/// </summary>
internal sealed class FlagStates(HybridCache cache, IServiceScopeFactory scopes)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private static readonly HybridCacheEntryOptions Entry = new() { Expiration = Lifetime, LocalCacheExpiration = Lifetime };

    /// <summary>The stored state of the flag, or null when it has no setting.</summary>
    public ValueTask<StoredState?> ReadAsync(FlagKey key, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(CacheKey(key), (scopes, key), static async (state, ct) =>
        {
            await using var scope = state.scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FlagsDbContext>();
            var setting = await db.Settings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Key == state.key, ct);
            return setting is null ? null : StoredState.Of(setting);
        }, Entry, cancellationToken: cancellationToken);

    /// <summary>Forgets the flag's state here, after a change was saved.</summary>
    public ValueTask ForgetAsync(FlagKey key, CancellationToken cancellationToken) => cache.RemoveAsync(CacheKey(key), cancellationToken);

    private static string CacheKey(FlagKey key) => $"flags:{key.Value}";
}
