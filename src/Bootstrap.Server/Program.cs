using System.Reflection;
using Bootstrap.BuildingBlocks.Chaos;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.Modules.Notifications;
using Bootstrap.Modules.Todos;
using Bootstrap.ServiceDefaults;
using Microsoft.OpenApi;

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
// OpenAPI 3.1, not the 3.2 default of .NET 11: the validators and EventCatalog read 3.1.
builder.Services.AddOpenApi(options =>
{
    options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Bootstrap API";
        document.Info.Description = "The HTTP API of Bootstrap's modules, described by ASP.NET Core from the endpoints.";
        return Task.CompletedTask;
    });
});
builder.Services.AddSingleton(TimeProvider.System);

IModule[] modules = [new TodosModule(), new NotificationsModule()];
foreach (var module in modules)
    module.Add(builder);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRequestTimeout();
app.UseChaos();

if (!describingOnly)
{
    foreach (var module in modules)
        await module.MigrateAsync(app.Services, app.Lifetime.ApplicationStopping);
}

if (app.Environment.IsDevelopment() && !describingOnly)
{
    foreach (var module in modules)
        await module.SeedDevelopmentAsync(app.Services, app.Lifetime.ApplicationStopping);
    app.MapOpenApi();
}

app.MapDefaultEndpoints();
app.MapFeatureFlags();
foreach (var module in modules)
    module.MapEndpoints(app);

await app.RunAsync();

public partial class Program;
