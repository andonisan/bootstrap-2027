using Bootstrap.BuildingBlocks.Authorization;

namespace Bootstrap.Modules.Todos.Features;

/// <summary>
/// What a caller may do with lists. Reading and writing are apart so that a read-only role is one line here, even though
/// today both realm roles grant both (docs/decisions/2026-12-06-sign-in-through-a-bff.md).
/// </summary>
internal static class TodosPermissions
{
    public static readonly Permission ListsRead = new("todos.lists.read", "Read the lists and their items.", Roles.Member, Roles.Admin);

    public static readonly Permission ListsWrite = new("todos.lists.write", "Create lists, add items and change them.", Roles.Member, Roles.Admin);
}
