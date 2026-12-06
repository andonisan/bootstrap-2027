using Microsoft.AspNetCore.Http;

namespace Bootstrap.BuildingBlocks.Authorization;

/// <summary>
/// Who the request being served is for, as the session's opaque user id (<c>sub</c>): never a name, a mail or a claim.
/// A handler that keeps who changed something, as an audit does, asks it. Who may do what is still decided at the
/// endpoint, and no module reads the request's user itself.
/// </summary>
public interface ICaller
{
    /// <summary>The user id of the session, or null without one.</summary>
    string? UserId { get; }
}

internal sealed class SessionCaller(IHttpContextAccessor http) : ICaller
{
    public string? UserId => http.HttpContext?.User.FindFirst(UserClaims.Id)?.Value;
}
