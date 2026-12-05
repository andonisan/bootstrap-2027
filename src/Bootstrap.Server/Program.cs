using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.Modules.Notifications;
using Bootstrap.Modules.Todos;
using Bootstrap.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainRuleExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddSingleton(TimeProvider.System);

IModule[] modules = [new TodosModule(), new NotificationsModule()];
foreach (var module in modules)
    module.Add(builder);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

foreach (var module in modules)
    await module.MigrateAsync(app.Services, app.Lifetime.ApplicationStopping);

if (app.Environment.IsDevelopment())
{
    foreach (var module in modules)
        await module.SeedDevelopmentAsync(app.Services, app.Lifetime.ApplicationStopping);
    app.MapOpenApi();
}

app.MapDefaultEndpoints();
foreach (var module in modules)
    module.MapEndpoints(app);

await app.RunAsync();

public partial class Program;
