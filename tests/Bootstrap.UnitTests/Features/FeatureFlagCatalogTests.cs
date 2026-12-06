using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Todos.Features;

namespace Bootstrap.UnitTests.Features;

public sealed class FeatureFlagCatalogTests
{
    private static FeatureFlag Flag(string key, string description = "Something new.", string owner = "Todos") =>
        new(key, description, owner, new DateOnly(2027, 1, 1));

    [Fact]
    public void The_catalog_holds_the_flags_it_is_given()
    {
        var catalog = new FeatureFlagCatalog([Flag("due-dates"), Flag("bulk-edit2")]);

        Assert.Equal(["bulk-edit2", "due-dates"], catalog.Flags.Select(flag => flag.Key).Order(StringComparer.Ordinal));
        Assert.True(catalog.Contains(Flag("due-dates")));
        Assert.False(catalog.Contains(Flag("other")));
    }

    [Fact]
    public void A_flag_that_only_shares_its_key_with_one_of_the_catalog_is_not_in_it() =>
        Assert.False(new FeatureFlagCatalog([Flag("due-dates")]).Contains(Flag("due-dates", owner: "Notifications")));

    [Theory]
    [InlineData("DueDates")]
    [InlineData("due_dates")]
    [InlineData("due--dates")]
    [InlineData("-due")]
    [InlineData("due-")]
    [InlineData("1due")]
    [InlineData("")]
    public void A_key_that_is_not_kebab_case_is_refused(string key)
    {
        var refused = Assert.Throws<ArgumentException>(() => new FeatureFlagCatalog([Flag(key)]));
        Assert.Contains("kebab-case", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(" ", "Todos")]
    [InlineData("Something new.", "")]
    public void A_flag_needs_a_description_and_an_owner(string description, string owner)
    {
        var refused = Assert.Throws<ArgumentException>(() => new FeatureFlagCatalog([Flag("due-dates", description, owner)]));
        Assert.Contains("description and an owner", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_key_is_declared_once()
    {
        var refused = Assert.Throws<ArgumentException>(() => new FeatureFlagCatalog([Flag("due-dates"), Flag("due-dates", owner: "Notifications")]));
        Assert.Contains("declared twice", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_due_dates_flag_belongs_to_Todos_and_has_a_day_to_be_removed_by()
    {
        var catalog = new FeatureFlagCatalog([TodosFlags.DueDates]);

        var flag = Assert.Single(catalog.Flags);
        Assert.Equal("due-dates", flag.Key);
        Assert.Equal("Todos", flag.Owner);
        Assert.True(flag.RemoveBy > new DateOnly(2026, 12, 6));
    }
}
