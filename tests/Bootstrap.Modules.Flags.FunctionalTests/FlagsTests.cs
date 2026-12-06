using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;

namespace Bootstrap.Modules.Flags.FunctionalTests;

/// <summary>
/// The admin API of the flags against SQL Server. A flag's state is global, so every test that changes one is in this
/// class, whose tests run one after another, and each sets the state it starts from.
/// </summary>
public sealed class FlagsTests(ApiFixture api)
{
    private const string LiveRefresh = "live-refresh";
    private const string HideCompleted = "hide-completed";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Change(string State, string[]? Roles = null, string[]? Users = null, int? Percentage = null);

    private static async Task<JsonElement> FlagAsync(HttpClient admin, string key)
    {
        var catalog = await admin.GetFromJsonAsync<JsonElement>("/api/admin/flags", Ct);
        return catalog.GetProperty("flags").EnumerateArray().Single(flag => flag.GetProperty("key").GetString() == key);
    }

    private static async Task<HttpResponseMessage> PutAsync(HttpClient admin, string key, Change change, string? version)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, new Uri($"/api/admin/flags/{key}", UriKind.Relative))
        {
            Content = JsonContent.Create(change),
        };
        if (version is not null)
            request.Headers.TryAddWithoutValidation("If-Match", $"\"{version}\"");
        return await admin.SendAsync(request, Ct);
    }

    /// <summary>Reads the flag's version and sets it, as the admin screen does.</summary>
    private static async Task<JsonElement> SetAsync(HttpClient admin, string key, Change change)
    {
        var version = (await FlagAsync(admin, key)).GetProperty("version").GetString();
        var response = await PutAsync(admin, key, change, version);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    private static async Task<string[]> FeaturesAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<string[]>("/api/features", Ct))!;

    private HttpClient Admin(string? userId = null) => api.CreateClient().SignedInAs(Roles.Admin, userId);

    private HttpClient Member(string? userId = null) => api.CreateClient().SignedInAs(Roles.Member, userId);

    private async Task<List<(string From, string To, string By)>> AuditAsync(string key)
    {
        await using var sql = new SqlConnection(api.ConnectionString);
        await sql.OpenAsync(Ct);
        await using var command = new SqlCommand("SELECT [From], [To], [By] FROM flags.Changes WHERE [Key] = @key ORDER BY [At]", sql);
        command.Parameters.AddWithValue("@key", key);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var rows = new List<(string, string, string)>();
        while (await reader.ReadAsync(Ct))
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        return rows;
    }

    [Fact]
    public async Task Without_the_permission_to_manage_flags_a_member_gets_a_403()
    {
        var member = Member();

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync(new Uri("/api/admin/flags", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PutAsync(member, LiveRefresh, new Change("On"), "AAAAAAAAB9E=")).StatusCode);
    }

    [Fact]
    public async Task An_admin_reads_each_flag_with_its_kind_the_states_it_can_take_here_and_its_version()
    {
        var catalog = await Admin().GetFromJsonAsync<JsonElement>("/api/admin/flags", Ct);

        Assert.Equal([Roles.Admin, Roles.Member], catalog.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
        var flags = catalog.GetProperty("flags").EnumerateArray().ToDictionary(flag => flag.GetProperty("key").GetString()!);
        Assert.Equal(["due-dates", HideCompleted, LiveRefresh], flags.Keys.Order(StringComparer.Ordinal));
        var dueDates = flags["due-dates"];
        Assert.Equal("Release", dueDates.GetProperty("kind").GetString());
        Assert.Empty(dueDates.GetProperty("states").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, dueDates.GetProperty("version").ValueKind);
        Assert.Equal(["Off", "On"], flags[LiveRefresh].GetProperty("states").EnumerateArray().Select(state => state.GetString()));
        Assert.Equal("Ops", flags[LiveRefresh].GetProperty("kind").GetString());
        Assert.Equal(["Off", "On", "Selected"], flags[HideCompleted].GetProperty("states").EnumerateArray().Select(state => state.GetString()));
        Assert.False(string.IsNullOrEmpty(flags[HideCompleted].GetProperty("version").GetString()));
    }

    [Fact]
    public async Task The_server_keeps_a_setting_for_each_ops_and_permission_flag_and_none_for_a_release_flag()
    {
        await using var sql = new SqlConnection(api.ConnectionString);
        await sql.OpenAsync(Ct);
        await using var command = new SqlCommand("SELECT [Key], [Kind] FROM flags.Settings ORDER BY [Key]", sql);
        await using var reader = await command.ExecuteReaderAsync(Ct);
        var rows = new List<string>();
        while (await reader.ReadAsync(Ct))
            rows.Add($"{reader.GetString(0)}:{reader.GetString(1)}");

        Assert.Equal([$"{HideCompleted}:Permission", $"{LiveRefresh}:Ops"], rows);
    }

    [Fact]
    public async Task A_change_is_seen_at_once_and_the_audit_keeps_who_made_it_from_what_to_what()
    {
        var who = $"admin-{Guid.NewGuid():N}";
        var admin = Admin(who);
        await SetAsync(admin, LiveRefresh, new Change("Off"));
        Assert.DoesNotContain(LiveRefresh, await FeaturesAsync(Member()));

        var saved = await SetAsync(admin, LiveRefresh, new Change("On"));

        Assert.Equal("On", saved.GetProperty("state").GetString());
        Assert.True(saved.GetProperty("on").GetBoolean());
        Assert.Contains(LiveRefresh, await FeaturesAsync(Member()));
        var (from, to, _) = Assert.Single(await AuditAsync(LiveRefresh), row => row.By == who && row.To.Contains("\"On\"", StringComparison.Ordinal));
        Assert.Equal("Off", JsonDocument.Parse(from).RootElement.GetProperty("state").GetString());
        Assert.Equal("On", JsonDocument.Parse(to).RootElement.GetProperty("state").GetString());
    }

    [Fact]
    public async Task Saving_what_a_flag_already_holds_writes_no_audit()
    {
        var admin = Admin();
        await SetAsync(admin, LiveRefresh, new Change("Off"));
        var before = (await AuditAsync(LiveRefresh)).Count;

        await SetAsync(admin, LiveRefresh, new Change("Off"));

        Assert.Equal(before, (await AuditAsync(LiveRefresh)).Count);
    }

    [Fact]
    public async Task A_change_made_from_a_stale_version_is_a_409_with_the_flag_as_it_is_now()
    {
        var first = Admin();
        var second = Admin();
        await SetAsync(first, LiveRefresh, new Change("Off"));
        var read = (await FlagAsync(second, LiveRefresh)).GetProperty("version").GetString();
        await SetAsync(first, LiveRefresh, new Change("On"));

        var refused = await PutAsync(second, LiveRefresh, new Change("Off"), read);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("urn:bootstrap:conflict:flag.changed", problem.GetProperty("type").GetString());
        var current = problem.GetProperty("current");
        Assert.Equal("On", current.GetProperty("state").GetString());
        Assert.NotEqual(read, current.GetProperty("version").GetString());
        Assert.Equal("On", (await FlagAsync(first, LiveRefresh)).GetProperty("state").GetString());
    }

    [Fact]
    public async Task A_change_without_the_version_read_is_refused()
    {
        var response = await PutAsync(Admin(), LiveRefresh, new Change("On"), version: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.True(problem.GetProperty("errors").TryGetProperty("IfMatch", out _), problem.ToString());
    }

    [Fact]
    public async Task A_release_flag_is_set_in_configuration_and_an_ops_flag_cannot_be_selected()
    {
        var admin = Admin();
        var version = (await FlagAsync(admin, LiveRefresh)).GetProperty("version").GetString();

        var release = await PutAsync(admin, "due-dates", new Change("On"), version);
        var selected = await PutAsync(admin, LiveRefresh, new Change("Selected", Roles: [Roles.Admin]), version);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, release.StatusCode);
        Assert.Equal("urn:bootstrap:rule:flag.in_configuration", (await release.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("type").GetString());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, selected.StatusCode);
        Assert.Equal("urn:bootstrap:rule:flag.not_selectable", (await selected.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("type").GetString());
    }

    [Fact]
    public async Task A_flag_outside_the_catalog_is_not_found_and_a_bad_audience_names_its_field()
    {
        var admin = Admin();
        var version = (await FlagAsync(admin, HideCompleted)).GetProperty("version").GetString();

        var missing = await PutAsync(admin, "no-such-flag", new Change("On"), version);
        var empty = await PutAsync(admin, HideCompleted, new Change("Selected"), version);
        var role = await PutAsync(admin, HideCompleted, new Change("Selected", Roles: ["owner"]), version);
        var share = await PutAsync(admin, HideCompleted, new Change("Selected", Percentage: 101), version);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        foreach (var (response, field) in new[] { (empty, "Audience"), (role, "Roles"), (share, "Percentage") })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.True((await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors").TryGetProperty(field, out _), field);
        }
    }

    [Fact]
    public async Task A_selected_flag_is_on_for_its_roles_and_its_users_and_off_for_the_rest()
    {
        var admin = Admin();
        var chosen = $"member-{Guid.NewGuid():N}";

        var saved = await SetAsync(admin, HideCompleted, new Change("Selected", Roles: [Roles.Admin], Users: [chosen]));

        Assert.Equal("Selected", saved.GetProperty("state").GetString());
        Assert.Equal([chosen], saved.GetProperty("audience").GetProperty("users").EnumerateArray().Select(user => user.GetString()));
        Assert.Contains(HideCompleted, await FeaturesAsync(Admin()));
        Assert.Contains(HideCompleted, await FeaturesAsync(Member(chosen)));
        Assert.DoesNotContain(HideCompleted, await FeaturesAsync(Member()));
        Assert.DoesNotContain(HideCompleted, await FeaturesAsync(api.CreateClient().WithoutSession()));

        await SetAsync(admin, HideCompleted, new Change("Off"));
        Assert.DoesNotContain(HideCompleted, await FeaturesAsync(Member(chosen)));
    }

    [Fact]
    public async Task A_selected_share_gives_each_user_the_same_answer_every_time()
    {
        var admin = Admin();
        await SetAsync(admin, HideCompleted, new Change("Selected", Percentage: 50));
        var members = Enumerable.Range(0, 20).Select(i => $"share-{i}").ToArray();

        var first = new List<bool>();
        foreach (var member in members)
            first.Add((await FeaturesAsync(Member(member))).Contains(HideCompleted));
        var again = new List<bool>();
        foreach (var member in members)
            again.Add((await FeaturesAsync(Member(member))).Contains(HideCompleted));

        Assert.Equal(first, again);
        Assert.Contains(true, first);
        Assert.Contains(false, first);
        await SetAsync(admin, HideCompleted, new Change("Off"));
    }

    [Fact]
    public async Task The_kill_switch_in_configuration_wins_over_a_flag_set_on_here()
    {
        await SetAsync(Admin(), LiveRefresh, new Change("On"));
        await using var killed = api.WithWebHostBuilder(builder => builder.UseSetting("FeatureFlags:ForceOff:live-refresh", "true"));
        var admin = killed.CreateClient().SignedInAs(Roles.Admin);

        var flag = await FlagAsync(admin, LiveRefresh);

        Assert.Equal("On", flag.GetProperty("state").GetString());
        Assert.True(flag.GetProperty("forcedOff").GetBoolean());
        Assert.False(flag.GetProperty("on").GetBoolean());
        Assert.DoesNotContain(LiveRefresh, await FeaturesAsync(killed.CreateClient().SignedInAs(Roles.Member)));
        Assert.Contains(LiveRefresh, await FeaturesAsync(Member()));
    }
}
