using System.Collections.Concurrent;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Bootstrap.AppHost;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(Bootstrap.ChaosTests.ChaosApp))]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace Bootstrap.ChaosTests;

public sealed class ChaosApp : IAsyncLifetime
{
    public const int RequestTimeoutSeconds = 3;
    public const int ConnectTimeoutSeconds = 5;
    public const int CommandTimeoutSeconds = 10;
    public const int SendTimeoutSeconds = 3;

    private readonly ConcurrentQueue<string> _apiLogs = new();
    private readonly CancellationTokenSource _stop = new();
    private TaskCompletionSource _logged = NewSignal();
    private readonly string _volume = $"bootstrap-chaos-{Guid.NewGuid():N}";
    private DistributedApplication? _app;

    public DistributedApplication App => _app ?? throw new InvalidOperationException("The app has not started.");

    public HttpClient Api { get; private set; } = null!;

    public HttpClient Anonymous { get; private set; } = null!;

    public HttpClient Mailpit { get; private set; } = null!;

    public string Database { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(TestContext.Current.CancellationToken);
        builder.Resources.Remove(builder.Resources.Single(resource => resource.Name == "web"));
        builder.UseBuiltOutput();

        var postgres = builder.Resources.OfType<PostgresServerResource>().Single();
        foreach (var mount in postgres.Annotations.OfType<ContainerMountAnnotation>().ToList())
            postgres.Annotations.Remove(mount);
        builder.CreateResourceBuilder(postgres).WithLifetime(ContainerLifetime.Session).WithDataVolume(_volume);

        builder.CreateResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource>("api")
            .WithEnvironment("Http__RequestTimeoutSeconds", RequestTimeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .WithEnvironment("Notifications__SendTimeout", TimeSpan.FromSeconds(SendTimeoutSeconds).ToString("c", System.Globalization.CultureInfo.InvariantCulture));

        _app = await builder.BuildAsync(TestContext.Current.CancellationToken);
        using var startup = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        await _app.StartAsync(startup.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("api", startup.Token);
        await _app.ResourceNotifications.WaitForResourceHealthyAsync("keycloak", startup.Token);
        _ = CollectApiLogsAsync(_stop.Token);
        Anonymous = _app.CreateHttpClient("api", "http");
        Api = _app.CreateHttpClient("api", "http");
        Api.Timeout = TimeSpan.FromSeconds(150);
        var session = await KeycloakSignIn.SessionAsync(Api.BaseAddress!, "member", startup.Token);
        Api.DefaultRequestHeaders.Add("Cookie", $"{KeycloakSignIn.SessionCookie}={session}");
        Mailpit = _app.CreateHttpClient("mailpit", "http");
        var database = await _app.GetConnectionStringAsync("bootstrap", startup.Token) ?? throw new InvalidOperationException("No connection string for bootstrap.");
        Database = new Npgsql.NpgsqlConnectionStringBuilder(database) { Pooling = false }.ConnectionString;
    }

    public async Task RunAsync(string resource, string command, InteractionInputCollection? arguments = null)
    {
        var result = await App.ResourceCommands.ExecuteCommandAsync(resource, command, arguments ?? new InteractionInputCollection([]), TestContext.Current.CancellationToken);
        Assert.True(result.Success, $"{resource} {command}: {result.Message}");
    }

    public int ApiLogMark => _apiLogs.Count;

    public async Task WaitForApiLogAsync(string text, TimeSpan within, int since = 0)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(within);
        while (true)
        {
            var next = Volatile.Read(ref _logged).Task;
            if (_apiLogs.Skip(since).Any(line => line.Contains(text, StringComparison.Ordinal)))
                return;
            await next.WaitAsync(deadline.Token);
        }
    }

    private async Task CollectApiLogsAsync(CancellationToken cancellationToken)
    {
        var api = App.Services.GetRequiredService<DistributedApplicationModel>().Resources.Single(resource => resource.Name == "api");
        var logs = App.Services.GetRequiredService<ResourceLoggerService>();
        await foreach (var batch in logs.WatchAsync(api).WithCancellation(cancellationToken))
        {
            foreach (var line in batch)
                _apiLogs.Enqueue(line.Content);
            Interlocked.Exchange(ref _logged, NewSignal()).TrySetResult();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        Api?.Dispose();
        Anonymous?.Dispose();
        Mailpit?.Dispose();
        if (_app is not null)
        {
            var runtime = _app.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["ASPIRE_CONTAINER_RUNTIME"] ?? "docker";
            await _app.StopAsync(CancellationToken.None);
            await _app.DisposeAsync();
            await RemoveVolumeAsync(runtime);
        }
        _stop.Dispose();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private async Task RemoveVolumeAsync(string runtime)
    {
        using var cli = System.Diagnostics.Process.Start(runtime, ["volume", "rm", "-f", _volume]);
        await cli.WaitForExitAsync(CancellationToken.None);
    }
}
