using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Modules.Flags.Persistence;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;

[assembly: AssemblyFixture(typeof(Bootstrap.Modules.Flags.FunctionalTests.ApiFixture))]

namespace Bootstrap.Modules.Flags.FunctionalTests;

/// <summary>
/// The whole server against a real SQL Server, where Flags keeps the state of the ops and permission flags. The
/// administration endpoints allow <see cref="SensitivePermitLimit"/> requests a minute here, so a test can read and
/// change a flag several times; RateLimitTests in Todos proves the real limit.
/// </summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const int SensitivePermitLimit = 1_000;

    public string ConnectionString { get; } = Required("BOOTSTRAP_TEST_CONNECTION");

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
        builder.UseSetting($"ConnectionStrings:{FlagsPersistence.ConnectionName}", ConnectionString);
        builder.UseSetting("ConnectionStrings:mailpit", _smtp);
        foreach (var schema in ModuleUsers.Schemas)
            builder.UseSetting($"ConnectionStrings:{FlagsPersistence.ConnectionName}-{schema}", ModuleUsers.For(schema));
        builder.UseSetting("Authentication:Oidc:ClientSecret", "test-secret");
        builder.UseSetting("RateLimiting:SensitivePermitLimit", SensitivePermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.ConfigureTestServices(services => services.AddTestSessions());
    }

    /// <summary>Every client is signed in as an admin of its own, over https so the session cookie's Secure flag holds.</summary>
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.SignedInAs(Roles.Admin);
    }

    public async ValueTask InitializeAsync()
    {
        await ModuleDatabase.EmptyAsync(ConnectionString, ModuleUsers.Schemas, TestContext.Current.CancellationToken);
        _ = Services;
    }
}
