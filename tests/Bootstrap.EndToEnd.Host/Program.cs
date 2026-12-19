using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.JavaScript;
using Aspire.Hosting.Testing;
using Bootstrap.AppHost;

var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(args);
builder.UseBuiltOutput();

var postgres = builder.Resources.OfType<PostgresServerResource>().Single();
foreach (var mount in postgres.Annotations.OfType<ContainerMountAnnotation>().ToList())
{
    postgres.Annotations.Remove(mount);
}

builder.CreateResourceBuilder(postgres).WithLifetime(ContainerLifetime.Session);

builder.CreateResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource>("api")
    .WithEnvironment("RateLimiting__TokenLimit", "1000")
    .WithEnvironment("RateLimiting__TokensPerPeriod", "200")
    .WithEnvironment("RateLimiting__SensitivePermitLimit", "100");

builder.CreateResourceBuilder<JavaScriptAppResource>("web")
    .WithRunScript("preview")
    .WithHttpHealthCheck("/");
await using var app = await builder.BuildAsync();
await app.StartAsync();

using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(5));
await app.ResourceNotifications.WaitForResourceHealthyAsync("keycloak", startup.Token);
await app.ResourceNotifications.WaitForResourceHealthyAsync("api", startup.Token);
await app.ResourceNotifications.WaitForResourceHealthyAsync("web", startup.Token);
await Console.Out.WriteLineAsync($"E2E_MAILPIT_URL={app.GetEndpoint("mailpit", "http")}");
await Console.Out.WriteLineAsync($"E2E_BASE_URL={app.GetEndpoint("web", "http")}");

await Console.In.ReadToEndAsync();
await app.StopAsync();
