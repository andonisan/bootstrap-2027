namespace Bootstrap.BuildingBlocks.Authorization;

/// <summary>The realm roles of Keycloak the server knows. A role it does not know grants nothing.</summary>
public static class Roles
{
    public const string Member = "member";
    public const string Admin = "admin";

    public static IReadOnlySet<string> All { get; } = new HashSet<string>([Member, Admin], StringComparer.Ordinal);
}

public static class UserClaims
{
    /// <summary>The opaque id Keycloak gives a user (<c>sub</c>), the only id telemetry carries.</summary>
    public const string Id = "sub";

    public const string Name = "name";

    public const string UserName = "preferred_username";

    public const string Role = "roles";
}
