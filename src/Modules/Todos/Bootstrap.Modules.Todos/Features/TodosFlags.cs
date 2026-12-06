using Bootstrap.BuildingBlocks.Features;

namespace Bootstrap.Modules.Todos.Features;

/// <summary>The flags of the Todos module. Each one is registered in <see cref="TodosModule"/> and guards its endpoints with RequireFlag.</summary>
internal static class TodosFlags
{
    public static readonly FeatureFlag DueDates = new(
        "due-dates",
        "Changing or clearing the due date of an item that already exists: PUT /api/lists/{listId}/items/{itemId}/due-date and the date field of each item in the web.",
        "Todos",
        new DateOnly(2027, 3, 31));
}
