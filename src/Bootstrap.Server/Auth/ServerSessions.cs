using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace Bootstrap.Server.Auth;

/// <summary>Sessions on the server, encrypted with Data Protection; the cookie holds a random key, and removing the entry revokes it.</summary>
internal sealed class ServerSessions(IDistributedCache cache, IDataProtectionProvider protection, IOptions<BffOptions> options, TimeProvider clock) : ITicketStore
{
    private const string Prefix = "bootstrap:session:";
    private readonly IDataProtector _protector = protection.CreateProtector("Bootstrap.Server.Sessions");

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = RandomNumberGenerator.GetHexString(64, lowercase: true);
        await RenewAsync(key, ticket);
        return key;
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket) =>
        cache.SetAsync(Prefix + key, _protector.Protect(TicketSerializer.Default.Serialize(ticket)), new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = ticket.Properties.ExpiresUtc ?? clock.GetUtcNow().Add(options.Value.SessionIdleTimeout),
        });

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var stored = await cache.GetAsync(Prefix + key);
        return stored is null ? null : TicketSerializer.Default.Deserialize(_protector.Unprotect(stored));
    }

    public Task RemoveAsync(string key) => cache.RemoveAsync(Prefix + key);
}

internal sealed class UseServerSessions(ServerSessions sessions) : IPostConfigureOptions<CookieAuthenticationOptions>
{
    public void PostConfigure(string? name, CookieAuthenticationOptions options)
    {
        if (string.Equals(name, CookieAuthenticationDefaults.AuthenticationScheme, StringComparison.Ordinal))
            options.SessionStore = sessions;
    }
}
