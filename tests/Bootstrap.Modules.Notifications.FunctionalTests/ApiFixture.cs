using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications.Mail;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(Bootstrap.Modules.Notifications.FunctionalTests.ApiFixture))]

namespace Bootstrap.Modules.Notifications.FunctionalTests;

/// <summary>The whole server against a real SQL Server, with its mail going to a real Mailpit, whose HTTP API the tests read.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public string ConnectionString { get; } = Required("BOOTSTRAP_TEST_CONNECTION");

    public Mailpit Mailpit { get; } = new(new Uri(Required("BOOTSTRAP_TEST_MAILPIT")));

    public DeliveryProbe Deliveries { get; } = new();

    /// <summary>Each module runs on a login of its own, with rights on its schema only.</summary>
    public ModuleUsers ModuleUsers { get; }

    public ApiFixture()
    {
        ModuleUsers = new ModuleUsers(ConnectionString);
        ClientOptions.BaseAddress = new Uri("https://localhost");
    }

    private readonly string _smtp = Required("BOOTSTRAP_TEST_SMTP");

    private static string Required(string variable) => Environment.GetEnvironmentVariable(variable)
        ?? throw new InvalidOperationException(
            $"{variable} is not set. Run the functional tests with `node scripts/verify.mjs --step test-functional`, which starts SQL Server and Mailpit and sets it.");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting($"ConnectionStrings:{NotificationsPersistence.ConnectionName}", ConnectionString);
        builder.UseSetting($"ConnectionStrings:{SmtpEndpoint.ConnectionName}", _smtp);
        foreach (var schema in ModuleUsers.Schemas)
            builder.UseSetting($"ConnectionStrings:{NotificationsPersistence.ConnectionName}-{schema}", ModuleUsers.For(schema));
        builder.UseSetting("Outbox:PollInterval", "00:00:00.100");
        builder.UseSetting("Authentication:Oidc:ClientSecret", "test-secret");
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

    public async ValueTask InitializeAsync()
    {
        await ModuleDatabase.EmptyAsync(ConnectionString, ModuleUsers.Schemas, TestContext.Current.CancellationToken);
        _ = Services;
    }

    public override async ValueTask DisposeAsync()
    {
        Mailpit.Dispose();
        await base.DisposeAsync();
    }
}
