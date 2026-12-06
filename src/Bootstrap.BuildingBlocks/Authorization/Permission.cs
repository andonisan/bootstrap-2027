namespace Bootstrap.BuildingBlocks.Authorization;

/// <summary>
/// Something a caller may do, named <c>&lt;area&gt;.&lt;thing&gt;.&lt;action&gt;</c> (<c>todos.lists.write</c>), and the realm roles
/// that grant it. The token carries roles only; the server translates them to permissions here, in code, so a permission
/// is renamed or regranted with a commit and never with a change in Keycloak.
/// </summary>
public sealed record Permission
{
    public Permission(string name, string description, params string[] grantedTo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        Name = name;
        Description = description;
        GrantedTo = grantedTo;
    }

    public string Name { get; }

    public string Description { get; }

    public IReadOnlyList<string> GrantedTo { get; }

    public string Policy => PermissionPolicies.Prefix + Name;

    public override string ToString() => Name;
}
