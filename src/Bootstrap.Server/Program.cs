using System.Reflection;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Chaos;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.RateLimiting;
using Bootstrap.Modules.Flags;
using Bootstrap.Modules.Notifications;
using Bootstrap.Modules.Todos;
using Bootstrap.Server;
using Bootstrap.Server.Auth;
using Bootstrap.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

// A Release build writes the OpenAPI document by running this entry point under GetDocument.Insider
// (Microsoft.Extensions.ApiDescription.Server), with no SQL Server and no SMTP server. The modules get connection
// strings that are never opened, so they register their services, and nothing migrates or seeds.
var describingOnly = string.Equals(Assembly.GetEntryAssembly()?.GetName().Name, "GetDocument.Insider", StringComparison.Ordinal);
if (describingOnly)
{
    builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["ConnectionStrings:bootstrap"] = "Server=unused;Database=unused",
        ["ConnectionStrings:mailpit"] = "Endpoint=smtp://unused:1025",
        ["Authentication:Oidc:ClientSecret"] = "unused",
        ["Authentication:Oidc:Authority"] = "https://unused/realms/bootstrap",
    });
}

// A registration that cannot be built, or a scoped service taken from the root, fails at startup in every environment.
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateOnBuild = true;
    options.ValidateScopes = true;
});

builder.AddServiceDefaults();
builder.Services.AddTracedProblemDetails();
builder.AddRequestTimeout();
builder.AddChaos();
builder.AddFeatureFlags();
builder.AddBff();
builder.Services.AddPermissions();
builder.AddRateLimits();
builder.Services.AddHttpLogs();
builder.Services.AddApiContract();
builder.Services.AddSingleton(TimeProvider.System);

IModule[] modules = [new TodosModule(), new NotificationsModule(), new FlagsModule()];
foreach (var module in modules)
    module.Add(builder);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpLogging();
app.UseNoStore();
app.UseCrossSiteRequestCheck();
app.UseRequestTimeout();
app.UseChaos();
app.UseAuthentication();
app.UseUserTelemetry();
app.UseRateLimiter();
app.UseAuthorization();

if (!describingOnly)
{
    foreach (var module in modules)
        await module.MigrateAsync(app.Services, app.Lifetime.ApplicationStopping);
}

if (app.Environment.IsDevelopment() && !describingOnly)
{
    foreach (var module in modules)
        await module.SeedDevelopmentAsync(app.Services, app.Lifetime.ApplicationStopping);
    app.MapOpenApi().AllowAnonymous();
}

app.MapDefaultEndpoints();
app.MapBff();
app.MapFeatureFlags();
foreach (var module in modules)
    module.MapEndpoints(app);

await app.RunAsync();
