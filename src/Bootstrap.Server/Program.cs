using System.Reflection;
using Bootstrap.BuildingBlocks.Chaos;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.Modules.Notifications;
using Bootstrap.Modules.Todos;
using Bootstrap.ServiceDefaults;
using Microsoft.AspNetCore.OpenApi;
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
    // Every use case nests a type named Request; its schema is named after the use case (CreateListRequest), as before
    // the slices, so the published contract keeps its names.
    options.CreateSchemaReferenceId = type => type.Type is { IsNested: true, Name: "Request", DeclaringType: { } useCase }
        ? useCase.Name + "Request"
        : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "Bootstrap API";
        document.Info.Description = "The HTTP API of Bootstrap's modules, described by ASP.NET Core from the endpoints.";
        // Paths in route order, not in the order the use cases are mapped, so renaming a use case leaves the contract as it is.
        var paths = new OpenApiPaths();
        foreach (var (route, item) in document.Paths.OrderBy(path => path.Key, StringComparer.Ordinal))
            paths.Add(route, item);
        document.Paths = paths;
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
