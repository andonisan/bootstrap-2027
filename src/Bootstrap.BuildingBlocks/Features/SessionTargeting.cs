using Bootstrap.BuildingBlocks.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.FeatureManagement.FeatureFilters;

namespace Bootstrap.BuildingBlocks.Features;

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
