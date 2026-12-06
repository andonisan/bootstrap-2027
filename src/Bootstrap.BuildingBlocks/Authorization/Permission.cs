namespace Bootstrap.BuildingBlocks.Authorization;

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
