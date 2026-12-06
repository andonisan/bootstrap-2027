using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications.FunctionalTests;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Specs.Support;

/// <summary>
/// The whole server for every scenario, as the Notifications functional tests run it: a real SQL Server with each module
/// on its own login, mail to a real Mailpit, and a probe that says when an event's handlers are done.
/// </summary>
public sealed class SpecsApp : WebApplicationFactory<Program>
{
    public SpecsApp()
    {
        ModuleUsers = new ModuleUsers(ConnectionString);
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    public string ConnectionString { get; } = Required("BOOTSTRAP_TEST_CONNECTION");

    public Mailpit Mailpit { get; } = new(new Uri(Required("BOOTSTRAP_TEST_MAILPIT")));

    public DeliveryProbe Deliveries { get; } = new();

    public ModuleUsers ModuleUsers { get; }

    private WebApplicationFactory<Program>? _dueDatesOff;

    /// <summary>
    /// A second server on the same database with the due-dates kill switch on, started the first time a scenario asks for
    /// it. Without the outbox's background services: the server of the run delivers every event.
    /// </summary>
    public WebApplicationFactory<Program> DueDatesOff => _dueDatesOff ??= WithWebHostBuilder(builder =>
    {
        builder.UseSetting("FeatureFlags:ForceOff:due-dates", "true");
        builder.ConfigureTestServices(services =>
        {
            foreach (var hosted in services.Where(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType?.Namespace?.StartsWith("Bootstrap.", StringComparison.Ordinal) == true).ToArray())
                services.Remove(hosted);
        });
    });

    private readonly string _smtp = Required("BOOTSTRAP_TEST_SMTP");

    private static string Required(string variable) => Environment.GetEnvironmentVariable(variable)
        ?? throw new InvalidOperationException(
            $"{variable} is not set. Run the specifications with `node scripts/verify.mjs --step specs`, which starts SQL Server and Mailpit and sets it.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:bootstrap", ConnectionString);
        builder.UseSetting("ConnectionStrings:mailpit", _smtp);
        builder.UseSetting("FeatureManagement:due-dates", "true");
        foreach (var schema in ModuleUsers.Schemas)
            builder.UseSetting($"ConnectionStrings:bootstrap-{schema}", ModuleUsers.For(schema));
        builder.UseSetting("Outbox:PollInterval", "00:00:00.100");
        builder.UseSetting("Authentication:Oidc:ClientSecret", "test-secret");
        builder.UseSetting("RateLimiting:TokenLimit", "1000"); // The full-list scenario adds 200 items at once; the functional tests check the bucket.
        builder.ConfigureTestServices(services => services
            .AddTestSessions()
            .AddSingleton(Deliveries)
            .AddIntegrationEventHandler<Assignment, DeliveryProbe>()
            .AddIntegrationEventHandler<Completion, DeliveryProbe>());
    }

    /// <summary>Every client is signed in as a member of its own, over https so the session cookie's Secure flag holds.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.SignedInAs(Roles.Member);
    }

    /// <summary>Waits until every event the outbox holds for the item has gone through the handlers, its mail included.</summary>
    public async Task HandledAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await HandledAsync<Assignment>(itemId, cancellationToken);
        await HandledAsync<Completion>(itemId, cancellationToken);
    }

    /// <summary>Publishes the item's event again, as a second delivery of the same outbox message, once the first is handled.</summary>
    public async Task RedeliverAsync<TEvent>(Guid itemId, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        var stored = await OutboxAsync<TEvent>(itemId, cancellationToken);
        var (type, payload) = stored.Count == 1 ? stored[0] : throw new InvalidOperationException($"{stored.Count} {typeof(TEvent).Name} for item {itemId} in the outbox");
        await Deliveries.DeliveredAsync<TEvent>(itemId, 1, cancellationToken);
        await Services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(type, payload, cancellationToken);
        await Deliveries.DeliveredAsync<TEvent>(itemId, 2, cancellationToken);
    }

    private async Task HandledAsync<TEvent>(Guid itemId, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        var stored = await OutboxAsync<TEvent>(itemId, cancellationToken);
        if (stored.Count > 0)
            await Deliveries.DeliveredAsync<TEvent>(itemId, stored.Count, cancellationToken);
    }

    /// <summary>The outbox rows of an item's events of one type. Todos writes them in the transaction of the change itself.</summary>
    private async Task<List<(string Type, string Payload)>> OutboxAsync<TEvent>(Guid itemId, CancellationToken cancellationToken)
    {
        await using var sql = new SqlConnection(ConnectionString);
        await sql.OpenAsync(cancellationToken);
        await using var command = new SqlCommand("SELECT Type, Payload FROM todos.OutboxMessages WHERE Type = @type AND Payload LIKE @item", sql);
        command.Parameters.AddWithValue("@type", typeof(TEvent).FullName);
        command.Parameters.AddWithValue("@item", $"%{itemId}%");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var rows = new List<(string, string)>();
        while (await reader.ReadAsync(cancellationToken))
            rows.Add((reader.GetString(0), reader.GetString(1)));
        return rows;
    }

    public override async ValueTask DisposeAsync()
    {
        Mailpit.Dispose();
        if (_dueDatesOff is not null)
            await _dueDatesOff.DisposeAsync();
        await base.DisposeAsync();
    }
}
