using System.Globalization;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Bootstrap.UnitTests.Todos;

public sealed class ValueTests
{
    private static readonly Guid Known = Guid.Parse("01950000-0000-7000-8000-000000000001", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_list_needs_a_name(string? name)
    {
        Assert.Equal(new Error.Rule(new RuleCode("list.name"), "The list name is required."), A.ErrorOf(ListName.Create(name)));
    }

    [Fact]
    public void A_list_name_has_a_maximum_length_and_one_that_fits_is_kept()
    {
        var fits = new string('a', ListName.MaxLength);

        Assert.Equal(fits, ListName.Create(fits).OrThrow().Value);
        Assert.Equal(fits, ListName.Create(fits).OrThrow().ToString());
        Assert.Equal(new Error.Rule(new RuleCode("list.name"), "The list name is at most 100 characters long."), A.ErrorOf(ListName.Create(fits + "a")));
    }

    [Fact]
    public void Texts_print_as_their_value()
    {
        Assert.Equal("Door", Title.Create(" Door ").OrThrow().ToString());
        Assert.Equal("ana", Assignee.Create(" ana ").OrThrow().ToString());
    }

    [Fact]
    public void A_list_id_is_a_version_7_guid_of_when_the_list_was_created()
    {
        var id = ListId.New(CreatedAt.From(A.Now));

        Assert.Equal(7, id.Value.Version);
        Assert.NotEqual(id, ListId.New(CreatedAt.From(A.Now)));
        Assert.Equal(Known, ListId.From(Known).Value);
    }

    [Fact]
    public void A_list_id_parses_from_a_route_and_prints_as_its_guid()
    {
        var text = Known.ToString();

        Assert.Equal(ListId.From(Known), ListId.Parse(text, CultureInfo.InvariantCulture));
        Assert.True(ListId.TryParse(text, CultureInfo.InvariantCulture, out var parsed));
        Assert.Equal(Known, parsed.Value);
        Assert.Equal(text, parsed.ToString());
        Assert.False(ListId.TryParse("not-a-guid", CultureInfo.InvariantCulture, out var nothing));
        Assert.Equal(Guid.Empty, nothing.Value);
        Assert.False(ListId.TryParse(null, CultureInfo.InvariantCulture, out _));
    }

    [Fact]
    public void An_item_id_parses_from_a_route_and_prints_as_its_guid()
    {
        var text = Known.ToString();

        Assert.Equal(7, ItemId.New(CreatedAt.From(A.Now)).Value.Version);
        Assert.Equal(ItemId.From(Known), ItemId.Parse(text, CultureInfo.InvariantCulture));
        Assert.True(ItemId.TryParse(text, CultureInfo.InvariantCulture, out var parsed));
        Assert.Equal(Known, parsed.Value);
        Assert.Equal(text, parsed.ToString());
        Assert.False(ItemId.TryParse("not-a-guid", CultureInfo.InvariantCulture, out var nothing));
        Assert.Equal(Guid.Empty, nothing.Value);
    }

    [Fact]
    public void Moments_come_from_the_clock()
    {
        var clock = new FakeTimeProvider(A.Now);

        Assert.Equal(A.Now, CreatedAt.Now(clock).Value);
        Assert.Equal(A.Now, CompletedAt.Now(clock).Value);
        Assert.Equal(A.Now, OccurredAt.Now(clock).Value);
    }

    [Fact]
    public void The_time_to_complete_is_from_creation_to_completion()
    {
        Assert.Equal(TimeSpan.FromHours(3), CreatedAt.From(A.Now).Until(CompletedAt.From(A.Now.AddHours(3))));
    }

    [Fact]
    public void A_due_date_has_passed_from_the_first_tick_of_the_next_day_in_utc()
    {
        var due = DueDate.From(new DateOnly(2027, 3, 1));
        var nextDay = new DateTimeOffset(2027, 3, 2, 0, 0, 0, TimeSpan.Zero);
        var halfPastElevenOnTheDueDayInMadrid = new DateTimeOffset(2027, 3, 1, 23, 30, 0, TimeSpan.FromHours(1));

        Assert.False(due.HasPassed(new FakeTimeProvider(nextDay.AddTicks(-1))));
        Assert.True(due.HasPassed(new FakeTimeProvider(nextDay)));
        Assert.True(due.HasPassed(new FakeTimeProvider(nextDay.AddTicks(1))));
        Assert.False(due.HasPassed(new FakeTimeProvider(halfPastElevenOnTheDueDayInMadrid)));
    }

    [Fact]
    public void A_missing_due_date_stays_missing()
    {
        Assert.Null(DueDate.From((DateOnly?)null));
        Assert.Equal(new DateOnly(2027, 3, 1), DueDate.From((DateOnly?)new DateOnly(2027, 3, 1))?.Value);
    }
}
