using Bootstrap.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddPostgres("postgres")
    .WithImageTag(PostgresImage.Tag)
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume()
    .WithChaosPauseCommands()
    .AddDatabase("bootstrap");

var todosSqlPassword = builder.AddParameter("todos-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var notificationsSqlPassword = builder.AddParameter("notifications-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var flagsSqlPassword = builder.AddParameter("flags-sql-password",
    new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);

var mailpit = builder.AddMailPit("mailpit")
    .WithChaosPauseCommands();

var bffClientSecret = builder.AddParameter("bff-client-secret",
    new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true, persist: true);
var keycloak = builder.AddKeycloak("keycloak")
    .WithoutHttpsCertificate()
    .WithRealmImport("./Realms")
    .WithEnvironment("BOOTSTRAP_BFF_CLIENT_SECRET", bffClientSecret)
    .WithChaosPauseCommands();

var api = builder.AddDotnetProject("api", "../Bootstrap.Server/Bootstrap.Server.csproj")
    .WithReference(database)
    .WithEnvironment("ConnectionStrings__bootstrap-todos",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};Username=bootstrap_todos;Password={todosSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-notifications",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};Username=bootstrap_notifications;Password={notificationsSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-flags",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};Username=bootstrap_flags;Password={flagsSqlPassword}"))
    .WaitFor(database)
    .WithReference(mailpit)
    .WaitFor(mailpit)
    .WithReference(keycloak)
    .WaitFor(keycloak)
    .WithEnvironment("Authentication__Oidc__ClientSecret", bffClientSecret)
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
