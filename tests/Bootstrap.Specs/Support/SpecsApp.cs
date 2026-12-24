using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications.FunctionalTests;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Bootstrap.Specs.Support;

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
            $"{variable} is not set. Run the specifications with `node scripts/verify.mjs --step specs`, which starts PostgreSQL and Mailpit and sets it.");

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
        builder.UseSetting("RateLimiting:TokenLimit", "1000");
        builder.ConfigureTestServices(services => services
            .AddTestSessions()
            .AddSingleton(Deliveries)
            .AddIntegrationEventHandler<Assignment, DeliveryProbe>()
            .AddIntegrationEventHandler<Completion, DeliveryProbe>()
            .AddIntegrationEventHandler<Nudge, DeliveryProbe>());
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.SignedInAs(Roles.Member);
    }

    public async Task HandledAsync(Guid itemId, CancellationToken cancellationToken)
    {
        await HandledAsync<Assignment>(itemId, cancellationToken);
        await HandledAsync<Completion>(itemId, cancellationToken);
        await HandledAsync<Nudge>(itemId, cancellationToken);
    }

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

    private async Task<List<(string Type, string Payload)>> OutboxAsync<TEvent>(Guid itemId, CancellationToken cancellationToken)
    {
        await using var sql = new NpgsqlConnection(ConnectionString);
        await sql.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""SELECT "Type", "Payload"::text FROM todos."OutboxMessages" WHERE "Type" = @type AND "Payload"->>'itemId' = @item""", sql);
        command.Parameters.AddWithValue("type", typeof(TEvent).FullName!);
        command.Parameters.AddWithValue("item", itemId.ToString());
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
