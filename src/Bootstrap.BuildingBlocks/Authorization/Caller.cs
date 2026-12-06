using Microsoft.AspNetCore.Http;

namespace Bootstrap.BuildingBlocks.Authorization;

public interface ICaller
{
    string? UserId { get; }
}

internal sealed class SessionCaller(IHttpContextAccessor http) : ICaller
{
    public string? UserId => http.HttpContext?.User.FindFirst(UserClaims.Id)?.Value;
}
