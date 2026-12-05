// Starts the AppHost for apps/web/e2e without the aspire CLI: docs/decisions/2026-12-05-e2e-with-playwright-test.md.
using Aspire.Hosting;
using Aspire.Hosting.Testing;

var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(args);
await using var app = await builder.BuildAsync();
await app.StartAsync();

using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(5));
await app.ResourceNotifications.WaitForResourceHealthyAsync("api", startup.Token);
await app.ResourceNotifications.WaitForResourceHealthyAsync("web", startup.Token);
await Console.Out.WriteLineAsync($"E2E_BASE_URL={app.GetEndpoint("web", "http")}");

await Console.In.ReadToEndAsync();
await app.StopAsync();
