using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(args);

var sql = builder.Resources.OfType<SqlServerServerResource>().Single();
foreach (var mount in sql.Annotations.OfType<ContainerMountAnnotation>().ToList())
{
    sql.Annotations.Remove(mount);
}

builder.CreateResourceBuilder(sql).WithLifetime(ContainerLifetime.Session);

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
