// Starts the AppHost for apps/web/e2e without the aspire CLI: docs/decisions/2026-12-05-e2e-with-playwright-test.md.
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(args);

// A throwaway SQL Server: without the data volume and the persistent lifetime, the tests never write to the dev database.
var sql = builder.Resources.OfType<SqlServerServerResource>().Single();
foreach (var mount in sql.Annotations.OfType<ContainerMountAnnotation>().ToList())
{
    sql.Annotations.Remove(mount);
}

builder.CreateResourceBuilder(sql).WithLifetime(ContainerLifetime.Session);

// Every test signs in as the same member, from parallel workers: one caller to the rate limiter, at many times a person's pace.
// The admin of the flags tests reads and saves the flags more than ten times a minute, the limit of the administration endpoints.
builder.CreateResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource>("api")
    .WithEnvironment("RateLimiting__TokenLimit", "1000")
    .WithEnvironment("RateLimiting__TokensPerPeriod", "200")
    .WithEnvironment("RateLimiting__SensitivePermitLimit", "100");
await using var app = await builder.BuildAsync();
await app.StartAsync();

using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(5));
await app.ResourceNotifications.WaitForResourceHealthyAsync("api", startup.Token);
await app.ResourceNotifications.WaitForResourceHealthyAsync("web", startup.Token);
await Console.Out.WriteLineAsync($"E2E_MAILPIT_URL={app.GetEndpoint("mailpit", "http")}");
await Console.Out.WriteLineAsync($"E2E_BASE_URL={app.GetEndpoint("web", "http")}");

await Console.In.ReadToEndAsync();
await app.StopAsync();
