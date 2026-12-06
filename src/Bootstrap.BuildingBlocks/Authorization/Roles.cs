namespace Bootstrap.BuildingBlocks.Authorization;

public static class Roles
{
    public const string Member = "member";
    public const string Admin = "admin";

    public static IReadOnlySet<string> All { get; } = new HashSet<string>([Member, Admin], StringComparer.Ordinal);
}

public static class UserClaims
{
    public const string Id = "sub";

    public const string Name = "name";

    public const string UserName = "preferred_username";

    public const string Role = "roles";
}
