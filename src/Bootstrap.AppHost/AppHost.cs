using Bootstrap.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddSqlServer("sql")
    .WithImageTag(SqlServerImage.Tag)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume()
    .WithChaosPauseCommands()
    .AddDatabase("bootstrap");

// Each module opens SQL Server with a login of its own, which sees only its schema; the API creates the logins on start
// (ModuleConnection, ModuleSqlUser). The last User ID and Password of a connection string are the ones SqlClient uses.
var todosSqlPassword = builder.AddParameter("todos-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var notificationsSqlPassword = builder.AddParameter("notifications-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var flagsSqlPassword = builder.AddParameter("flags-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);

var mailpit = builder.AddMailPit("mailpit")
    .WithChaosPauseCommands();

// Sign-in (docs/decisions/2026-12-06-sign-in-through-a-bff.md): a Keycloak with the development realm of Realms/, imported
// on every start, so its roles, its client and its two test users are what the repository says. The client's secret is
// a parameter like the SQL passwords: generated on the first start, kept in user secrets, never in the repository.
var bffClientSecret = builder.AddParameter("bff-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true, persist: true);
// On http, like the API and the web: the browser and the API reach it on localhost, and neither has to trust the
// development certificate (CI has none).
#pragma warning disable ASPIRECERTIFICATES001 // WithoutHttpsCertificate is experimental in Aspire 17; it is the only way to keep Keycloak on http.
var keycloak = builder.AddKeycloak("keycloak")
    .WithoutHttpsCertificate()
    .WithRealmImport("./Realms")
    .WithEnvironment("BOOTSTRAP_BFF_CLIENT_SECRET", bffClientSecret)
    .WithChaosPauseCommands();
#pragma warning restore ASPIRECERTIFICATES001

var api = builder.AddDotnetProject("api", "../Bootstrap.Server/Bootstrap.Server.csproj")
    .WithReference(database)
    .WithEnvironment("ConnectionStrings__bootstrap-todos",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_todos;Password={todosSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-notifications",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_notifications;Password={notificationsSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-flags",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_flags;Password={flagsSqlPassword}"))
    .WaitFor(database)
    .WithReference(mailpit)
    .WaitFor(mailpit)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WithEnvironment("Authentication__Oidc__ClientSecret", bffClientSecret)
    // Release flags (docs/decisions/2026-12-06-feature-flags-in-code.md): off unless configured, on where the app runs
    // for development, the end-to-end tests and the chaos tests, so every flagged piece is exercised before it reaches production.
    // The ops and permission flags are set from the admin screen, in SQL Server (docs/decisions/2026-12-06-flags-managed-from-a-screen.md).
    .WithEnvironment("FeatureManagement__due-dates", "true")
    .WithHttpHealthCheck("/health")
    .WithChaosFaultCommands();

builder.AddJavaScriptApp("web", "../../apps/web", "dev")
    .WithPnpm()
    .WithHttpEndpoint(env: "PORT")
    .WithEnvironment("API_URL", api.GetEndpoint("http"))
    .WithExternalHttpEndpoints()
    .WaitFor(api);

builder.AddCiPipeline();

await builder.Build().RunAsync();
