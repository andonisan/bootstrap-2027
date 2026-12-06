using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Flags.Persistence;

internal sealed record StoredState(string State, string[] Roles, string[] Users, int Percentage)
{
    public static StoredState Of(FlagSetting setting) =>
        new(setting.State.ToString(), [.. setting.Roles.Names], [.. setting.Users.Ids], setting.Rollout.Value);
}

internal sealed class FlagStates(HybridCache cache, IServiceScopeFactory scopes)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    private static readonly HybridCacheEntryOptions Entry = new() { Expiration = Lifetime, LocalCacheExpiration = Lifetime };

    public ValueTask<StoredState?> ReadAsync(FlagKey key, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(CacheKey(key), (scopes, key), static async (state, ct) =>
        {
            await using var scope = state.scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<FlagsDbContext>();
            var setting = await db.Settings.AsNoTracking().FirstOrDefaultAsync(setting => setting.Key == state.key, ct);
            return setting is null ? null : StoredState.Of(setting);
        }, Entry, cancellationToken: cancellationToken);

    public ValueTask ForgetAsync(FlagKey key, CancellationToken cancellationToken) => cache.RemoveAsync(CacheKey(key), cancellationToken);

    private static string CacheKey(FlagKey key) => $"flags:{key.Value}";
}
