using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags.Domain;
using Bootstrap.Modules.Flags.Features.Flags;
using Bootstrap.Modules.Flags.Persistence;
using TargetingFilterSettings = Microsoft.FeatureManagement.FeatureFilters.TargetingFilterSettings;
using Audience = Bootstrap.Modules.Flags.Domain.Audience;
using static Bootstrap.UnitTests.Todos.A;

namespace Bootstrap.UnitTests.Flags;

public sealed class FlagsDomainTests
{
    private static readonly ChangedAt At = ChangedAt.Now(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(Now));

    private static ChangedBy By => ChangedBy.Create("user-1").OrThrow();

    private static FlagKey Key => FlagKey.Create("hide-completed").OrThrow();

    private static Audience Admins => new(RoleList.Create([Roles.Admin], Roles.All).OrThrow(), UserList.None, Rollout.None);

    private static FlagChoice Choice(FlagState state, Audience? audience = null) => FlagChoice.Create(state, audience ?? Audience.Nobody).OrThrow();

    private static string CodeOf<T>(Result<T> result) => ErrorOf(result).Code;

    [Theory]
    [InlineData("hide-completed", true)]
    [InlineData("a1", true)]
    [InlineData("Hide", false)]
    [InlineData("hide--completed", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_key_is_kebab_case(string? value, bool valid) =>
        Assert.Equal(valid, FlagKey.Create(value) is FlagKey);

    [Fact]
    public void A_key_is_at_most_64_characters()
    {
        Assert.Equal("a" + new string('b', 63), FlagKey.Create("a" + new string('b', 63)).OrThrow().ToString());
        Assert.Equal(FlagsErrors.Codes.Key, CodeOf(FlagKey.Create(new string('a', 65))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("user 1")]
    public void A_change_needs_the_id_of_who_makes_it(string? id) =>
        Assert.Equal(FlagsErrors.Codes.Caller, CodeOf(ChangedBy.Create(id)));

    [Fact]
    public void Who_is_at_most_128_characters_and_kept_as_given()
    {
        Assert.Equal("user-1", By.ToString());
        Assert.Equal(FlagsErrors.Codes.Caller, CodeOf(ChangedBy.Create(new string('u', 129))));
    }

    [Fact]
    public void Roles_are_known_ones_trimmed_sorted_and_each_once()
    {
        var roles = RoleList.Create([" member", "admin", "member", ""], Roles.All).OrThrow();

        Assert.Equal(["admin", "member"], roles.Names);
        Assert.Equal("admin,member", roles.Value);
        Assert.Empty(RoleList.Create(null, Roles.All).OrThrow().Names);
        var unknown = Assert.IsType<Error.Validation>(ErrorOf(RoleList.Create(["owner"], Roles.All)));
        Assert.Equal("Roles", unknown.Field);
        Assert.Contains("admin, member", unknown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Users_are_ids_of_letters_digits_and_a_few_signs()
    {
        Assert.Equal(["a.b@c:d", "user_1"], UserList.Create(["user_1", "a.b@c:d", "user_1"]).OrThrow().Ids);
        Assert.Empty(UserList.None.Ids);
        Assert.Equal(FlagsErrors.Codes.User, CodeOf(UserList.Create(["user 1"])));
        Assert.Equal(FlagsErrors.Codes.User, CodeOf(UserList.Create(["user/1"])));
        Assert.Equal(FlagsErrors.Codes.User, CodeOf(UserList.Create([new string('u', UserList.MaxLength + 1)])));
        Assert.NotNull(UserList.Create([new string('u', UserList.MaxLength)]).OrThrow().Value);
    }

    [Fact]
    public void A_flag_is_on_for_at_most_50_users_by_id()
    {
        Assert.Equal(UserList.MaxCount, UserList.Create(Enumerable.Range(0, UserList.MaxCount).Select(i => $"u{i}")).OrThrow().Ids.Count);
        var refused = Assert.IsType<Error.Validation>(ErrorOf(UserList.Create(Enumerable.Range(0, UserList.MaxCount + 1).Select(i => $"u{i}"))));
        Assert.Contains("at most 50", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    [InlineData(37, 37)]
    public void The_rollout_is_a_percentage(int? percent, int value) =>
        Assert.Equal(value, Rollout.Create(percent).OrThrow().Value);

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void A_rollout_outside_0_to_100_is_refused(int percent) =>
        Assert.Equal(FlagsErrors.Codes.Rollout, CodeOf(Rollout.Create(percent)));

    [Fact]
    public void An_audience_is_empty_only_with_no_role_no_user_and_no_share()
    {
        Assert.True(Audience.Nobody.IsEmpty);
        Assert.False(Admins.IsEmpty);
        Assert.False((Audience.Nobody with { Users = UserList.Create(["u"]).OrThrow() }).IsEmpty);
        Assert.False((Audience.Nobody with { Rollout = Rollout.Create(1).OrThrow() }).IsEmpty);
    }

    [Theory]
    [InlineData("Off")]
    [InlineData("On")]
    public void Off_and_on_keep_no_audience(string state) =>
        Assert.Equal(Audience.Nobody, FlagChoice.Create(state, Admins).OrThrow().Audience);

    [Fact]
    public void Selected_keeps_its_audience_and_needs_one()
    {
        Assert.Equal(Admins, FlagChoice.Create("Selected", Admins).OrThrow().Audience);
        Assert.Equal(FlagsErrors.Codes.Audience, CodeOf(FlagChoice.Create("Selected", Audience.Nobody)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("off")]
    [InlineData("Maybe")]
    public void A_state_is_named_as_the_API_names_it(string? state) =>
        Assert.Equal(FlagsErrors.Codes.State, CodeOf(FlagChoice.Create(state, Audience.Nobody)));

    [Fact]
    public void A_setting_starts_off_and_a_change_raises_what_it_was_and_what_it_is()
    {
        var setting = FlagSetting.Register(Key, StoredKind.Permission);
        Assert.Equal(FlagState.Off, setting.State);

        setting.Change(Choice(FlagState.Selected, Admins), By, At).OrThrow();

        Assert.Equal(FlagState.Selected, setting.State);
        Assert.Equal(Admins, setting.Audience);
        var changed = Assert.IsType<FlagChanged>(Assert.Single(setting.DomainEvents));
        Assert.Equal("""{"state":"Off","roles":[],"users":[],"percentage":0}""", changed.From.ToString());
        Assert.Equal("""{"state":"Selected","roles":["admin"],"users":[],"percentage":0}""", changed.To.ToString());
        Assert.Equal(By, changed.By);
        Assert.Equal(At, changed.At);

        var audit = FlagChange.Of(changed);
        Assert.Equal((Key, changed.From, changed.To, By, At), (audit.Key, audit.From, audit.To, audit.By, audit.At));
        Assert.Equal(7, audit.Id.Value.Version);
        Assert.Equal(audit.Id.Value.ToString(), audit.Id.ToString());
    }

    [Fact]
    public void Choosing_what_the_setting_already_holds_raises_nothing()
    {
        var setting = FlagSetting.Register(Key, StoredKind.Ops);

        setting.Change(Choice(FlagState.Off), By, At).OrThrow();

        Assert.Empty(setting.DomainEvents);
    }

    [Fact]
    public void An_ops_flag_cannot_be_selected()
    {
        var setting = FlagSetting.Register(Key, StoredKind.Ops);

        Assert.Equal(FlagsErrors.Codes.NotSelectable, CodeOf(setting.Change(Choice(FlagState.Selected, Admins), By, At)));
        Assert.Equal(FlagState.Off, setting.State);
    }

    [Fact]
    public void A_selected_flag_moved_to_ops_goes_off_and_one_that_is_on_stays_on()
    {
        var selected = FlagSetting.Register(Key, StoredKind.Permission);
        selected.Change(Choice(FlagState.Selected, Admins), By, At).OrThrow();
        var on = FlagSetting.Register(Key, StoredKind.Permission);
        on.Change(Choice(FlagState.On), By, At).OrThrow();

        selected.Reclassify(StoredKind.Ops);
        on.Reclassify(StoredKind.Ops);

        Assert.Equal((StoredKind.Ops, FlagState.Off, Audience.Nobody), (selected.Kind, selected.State, selected.Audience));
        Assert.Equal((StoredKind.Ops, FlagState.On), (on.Kind, on.State));
    }

    [Fact]
    public void The_version_travels_as_a_strong_entity_tag_with_the_row_xmin()
    {
        const uint version = 2001;
        var written = FlagVersion.Write(version);

        Assert.Equal("2001", written);
        Assert.Equal(version, FlagVersion.Read($"\"{written}\"").OrThrow());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"\"")]
    [InlineData("2001")]
    [InlineData("W/\"2001\"")]
    [InlineData("\"not a number\"")]
    [InlineData("\"-1\"")]
    [InlineData("\" 2001\"")]
    [InlineData("\"4294967296\"")]
    public void A_missing_or_malformed_If_Match_is_refused(string? ifMatch)
    {
        var refused = Assert.IsType<Error.Validation>(ErrorOf(FlagVersion.Read(ifMatch)));
        Assert.Equal("IfMatch", refused.Field);
    }

    [Fact]
    public void Off_has_no_filter_on_is_always_on_and_selected_targets_its_audience()
    {
        Assert.Empty(StoredFlagDefinitions.Definition("a", null).EnabledFor);
        Assert.Empty(StoredFlagDefinitions.Definition("a", new StoredState("Off", [], [], 0)).EnabledFor);
        Assert.Equal(StoredFlagDefinitions.AlwaysOn, Assert.Single(StoredFlagDefinitions.Definition("a", new StoredState("On", [], [], 0)).EnabledFor).Name);

        var selected = Assert.Single(StoredFlagDefinitions.Definition("a", new StoredState("Selected", ["admin"], ["user-1"], 10)).EnabledFor);

        Assert.Equal(StoredFlagDefinitions.Targeting, selected.Name);
        var audience = Assert.IsType<TargetingFilterSettings>(selected.ParametersObject).Audience;
        Assert.Equal(["user-1"], audience.Users);
        var group = Assert.Single(audience.Groups);
        Assert.Equal(("admin", 100.0), (group.Name, group.RolloutPercentage));
        Assert.Equal(10, audience.DefaultRolloutPercentage);
    }
}
