using System.Net;
using System.Net.Http.Json;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Notifications.Domain;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

public sealed class NotificationsTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewAssignee(string name) => $"{name}-{Guid.NewGuid():N}"[..20];

    private sealed record Created(Guid Id);

    private sealed record StoredMessage(Guid Id, string Type, string Payload);

    private async Task<(Guid List, Guid Item)> AddItemAsync(string title, string? assignee, string? dueDate = null)
    {
        var list = await _client.PostAsJsonAsync("/api/lists", new { name = $"Notifications {Guid.NewGuid():N}"[..30] }, Ct);
        var listId = (await list.Content.ReadFromJsonAsync<Created>(Ct))!.Id;
        var item = await _client.PostAsJsonAsync($"/api/lists/{listId}/items", new { title, assignee, dueDate }, Ct);
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        return (listId, (await item.Content.ReadFromJsonAsync<Created>(Ct))!.Id);
    }

    private async Task<StoredMessage> OutboxMessageAsync<TEvent>(Guid itemId)
    {
        await using var sql = new SqlConnection(api.ConnectionString);
        await sql.OpenAsync(Ct);
        await using var command = new SqlCommand("SELECT Id, Type, Payload FROM todos.OutboxMessages WHERE Type = @type AND Payload LIKE @item", sql);
        command.Parameters.AddWithValue("@type", typeof(TEvent).FullName);
        command.Parameters.AddWithValue("@item", $"%{itemId}%");
        await using var reader = await command.ExecuteReaderAsync(Ct);
        Assert.True(await reader.ReadAsync(Ct), $"no {typeof(TEvent).Name} for item {itemId} in the outbox");
        return new StoredMessage(reader.GetGuid(0), reader.GetString(1), reader.GetString(2));
    }

    [Fact]
    public async Task Assigning_an_item_mails_the_assignee_once()
    {
        var assignee = NewAssignee("ana");

        var (_, item) = await AddItemAsync("Book the van", assignee, "2027-03-01");

        await api.Deliveries.DeliveredAsync<Assignment>(item, 1, Ct);
        Assert.Equal(["Assigned to you: Book the van"], await api.Mailpit.SubjectsSentToAsync($"{assignee}@bootstrap.test", Ct));
    }

    [Fact]
    public async Task Completing_an_item_mails_the_assignee_that_it_is_done()
    {
        var address = $"{NewAssignee("bea")}@example.test";
        var (list, item) = await AddItemAsync("Send the invites", address);

        var completed = await _client.PostAsync($"/api/lists/{list}/items/{item}/complete", null, Ct);
        await _client.PostAsync($"/api/lists/{list}/items/{item}/complete", null, Ct);

        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        await api.Deliveries.DeliveredAsync<Completion>(item, 1, Ct);
        var subjects = await api.Mailpit.SubjectsSentToAsync(address, Ct);
        Assert.Equal(["Assigned to you: Send the invites", "Done: Send the invites"], subjects.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_redelivered_event_sends_no_second_mail()
    {
        var assignee = NewAssignee("carla");
        var address = $"{assignee}@bootstrap.test";
        var (_, item) = await AddItemAsync("Water the plants", assignee);
        await api.Deliveries.DeliveredAsync<Assignment>(item, 1, Ct);
        var stored = await OutboxMessageAsync<Assignment>(item);

        var handlers = await api.Services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(stored.Type, stored.Payload, Ct);

        Assert.Equal(2, handlers);
        await api.Deliveries.DeliveredAsync<Assignment>(item, 2, Ct);
        Assert.Equal(["Assigned to you: Water the plants"], await api.Mailpit.SubjectsSentToAsync(address, Ct));
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        Assert.Equal(1, await db.Notifications.CountAsync(notification => notification.MessageId == MessageId.From(stored.Id), Ct));
        Assert.Equal(1, await db.Inbox.CountAsync(message => message.MessageId == stored.Id, Ct));
    }

    [Fact]
    public async Task Completing_an_unassigned_item_is_handled_without_mail()
    {
        var (list, item) = await AddItemAsync("Order coffee", null);

        await _client.PostAsync($"/api/lists/{list}/items/{item}/complete", null, Ct);

        await api.Deliveries.DeliveredAsync<Completion>(item, 1, Ct);
        var stored = await OutboxMessageAsync<Completion>(item);
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        Assert.True(await db.Inbox.AnyAsync(message => message.MessageId == stored.Id, Ct));
        Assert.False(await db.Notifications.AnyAsync(notification => notification.MessageId == MessageId.From(stored.Id), Ct));
    }

    [Fact]
    public async Task Notifications_opens_SQL_Server_with_the_connection_string_Todos_uses()
    {
        await using var scope = api.Services.CreateAsyncScope();
        var connectionString = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.GetConnectionString();

        var opened = new SqlConnectionStringBuilder(connectionString);
        opened.Remove("Application Name"); // EF Core adds its own name, the same for every DbContext.

        // The same server, database and limits as Todos, on the module's own login (ModuleConnection).
        var configuration = api.Services.GetRequiredService<IConfiguration>();
        var shared = new SqlConnectionStringBuilder(SqlServerConnectionString.From(configuration, NotificationsPersistence.ConnectionName));
        Assert.Equal(ModuleConnection<NotificationsDbContext>.From(configuration, NotificationsPersistence.ConnectionName, NotificationsDbContext.Schema).Runtime, opened.ConnectionString);
        Assert.Equal((shared.DataSource, shared.InitialCatalog), (opened.DataSource, opened.InitialCatalog));
        Assert.Equal(new SqlConnectionStringBuilder(api.ModuleUsers.For("notifications")).UserID, opened.UserID);
        Assert.Equal(SqlServerConnectionString.ConnectTimeoutSeconds, opened.ConnectTimeout);
        Assert.Equal(PoolBlockingPeriod.NeverBlock, opened.PoolBlockingPeriod);
    }
}
