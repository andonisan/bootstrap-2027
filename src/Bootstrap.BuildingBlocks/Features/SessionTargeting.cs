using Bootstrap.BuildingBlocks.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.FeatureManagement.FeatureFilters;

namespace Bootstrap.BuildingBlocks.Features;

/// <summary>
/// Who a flag's audience is matched against: the session's opaque user id (<c>sub</c>) and its roles as groups. The same
/// user gets the same answer on every request, and in every session, because the targeting filter hashes the id with the
/// flag's key for a percentage. A caller without a session has no context, so a flag on for a selected audience is off
/// for them.
/// </summary>
internal sealed class SessionTargeting(IHttpContextAccessor http) : ITargetingContextAccessor
{
    public ValueTask<TargetingContext?> GetContextAsync()
    {
        var user = http.HttpContext?.User;
        return ValueTask.FromResult(user?.FindFirst(UserClaims.Id)?.Value is { Length: > 0 } id
            ? new TargetingContext { UserId = id, Groups = [.. user.FindAll(UserClaims.Role).Select(role => role.Value)] }
            : null);
    }
}
