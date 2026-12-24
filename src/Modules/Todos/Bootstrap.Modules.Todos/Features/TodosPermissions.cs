using Bootstrap.BuildingBlocks.Authorization;

namespace Bootstrap.Modules.Todos.Features;

internal static class TodosPermissions
{
    public static readonly Permission ListsRead = new("todos.lists.read", "Read the lists and their items.", Roles.Member, Roles.Admin);

    public static readonly Permission ListsWrite = new("todos.lists.write", "Create lists, add items and change them.", Roles.Member, Roles.Admin);

    public static readonly Permission ItemsNudge = new("todos.items.nudge", "Nudge the assignee of an overdue item.", Roles.Admin);
}
