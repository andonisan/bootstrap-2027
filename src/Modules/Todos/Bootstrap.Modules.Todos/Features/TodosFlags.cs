using Bootstrap.BuildingBlocks.Features;

namespace Bootstrap.Modules.Todos.Features;

/// <summary>
/// The flags of the Todos module, each registered in <see cref="TodosModule"/>. A release flag guards its endpoints with
/// RequireFlag; an ops or permission flag here changes only what the web shows, and its state is set from the admin screen.
/// </summary>
internal static class TodosFlags
{
    public static readonly FeatureFlag DueDates = new(
        "due-dates",
        "Changing or clearing the due date of an item that already exists: PUT /api/lists/{listId}/items/{itemId}/due-date and the date field of each item in the web.",
        "Todos",
        new DateOnly(2027, 3, 31));

    public static readonly FeatureFlag LiveRefresh = new(
        "live-refresh",
        "The web reads the lists and the open list again every 10 seconds, so a change made elsewhere shows without a reload. Turn it off to shed that load.",
        "Todos",
        RemoveBy: null,
        FlagKind.Ops);

    public static readonly FeatureFlag HideCompleted = new(
        "hide-completed",
        "A checkbox on a list that hides its done items, for the audience the flag is on for while it is tried out.",
        "Todos",
        RemoveBy: null,
        FlagKind.Permission);
}
