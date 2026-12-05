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

var mailpit = builder.AddMailPit("mailpit")
    .WithChaosPauseCommands();

var api = builder.AddDotnetProject("api", "../Bootstrap.Server/Bootstrap.Server.csproj")
    .WithReference(database)
    .WithEnvironment("ConnectionStrings__bootstrap-todos",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_todos;Password={todosSqlPassword}"))
    .WithEnvironment("ConnectionStrings__bootstrap-notifications",
        ReferenceExpression.Create($"{database.Resource.ConnectionStringExpression};User ID=bootstrap_notifications;Password={notificationsSqlPassword}"))
    .WaitFor(database)
    .WithReference(mailpit)
    .WaitFor(mailpit)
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
