using System.Security.Claims;
using System.Text.RegularExpressions;

namespace Bootstrap.BuildingBlocks.Authorization;

public sealed partial class PermissionCatalog
{
    private readonly Dictionary<string, Permission> _byName;

    public PermissionCatalog(IEnumerable<Permission> permissions)
    {
        _byName = new Dictionary<string, Permission>(StringComparer.Ordinal);
        foreach (var permission in permissions)
        {
            if (!NamePattern().IsMatch(permission.Name))
                throw new InvalidOperationException($"The permission '{permission.Name}' is not named area.thing.action in lower case.");
            if (!_byName.TryAdd(permission.Name, permission))
                throw new InvalidOperationException($"The permission '{permission.Name}' is registered twice.");
            if (permission.GrantedTo.Count == 0)
                throw new InvalidOperationException($"No role grants the permission '{permission.Name}'.");
            if (permission.GrantedTo.FirstOrDefault(role => !Roles.All.Contains(role)) is { } unknown)
                throw new InvalidOperationException($"The permission '{permission.Name}' is granted to '{unknown}', a role the server does not know.");
        }
    }

    public IReadOnlyCollection<Permission> All => _byName.Values;

    public bool Contains(string name) => _byName.ContainsKey(name);

    public IReadOnlyList<string> Of(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return [];
        var roles = user.FindAll(UserClaims.Role).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        return [.. _byName.Values.Where(permission => permission.GrantedTo.Any(roles.Contains)).Select(permission => permission.Name).Order(StringComparer.Ordinal)];
    }

    [GeneratedRegex("^[a-z][a-z-]*(\\.[a-z][a-z-]*){1,2}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex NamePattern();
}
