using System.Collections.Concurrent;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Bootstrap.AppHost;
using Microsoft.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(Bootstrap.ChaosTests.ChaosApp))]
[assembly: CollectionBehavior(CollectionBehavior.CollectionPerAssembly)]

namespace Bootstrap.ChaosTests;

/// <summary>
/// The AppHost as `aspire start` runs it, with its chaos commands and Mailpit, without the web, with a 3 s request timeout,
/// a 3 s SMTP send timeout and a throwaway SQL Server whose data lives in a volume of its own (stopping and starting the
/// container keeps the database), removed at the end.
/// </summary>
public sealed class ChaosApp : IAsyncLifetime
{
    public const int RequestTimeoutSeconds = 3;
    public const int ConnectTimeoutSeconds = 5;
    public const int SendTimeoutSeconds = 3;

    private readonly ConcurrentQueue<string> _apiLogs = new();
    private readonly CancellationTokenSource _stop = new();
    private TaskCompletionSource _logged = NewSignal();
    private readonly string _volume = $"bootstrap-chaos-{Guid.NewGuid():N}";
    private DistributedApplication? _app;

    public DistributedApplication App => _app ?? throw new InvalidOperationException("The app has not started.");

    /// <summary>The API, signed in as the development realm's member: every request carries that session's cookie.</summary>
    public HttpClient Api { get; private set; } = null!;

    /// <summary>The API without a session, for signing in.</summary>
    public HttpClient Anonymous { get; private set; } = null!;

    /// <summary>Mailpit's HTTP API, which answers only while the container runs.</summary>
    public HttpClient Mailpit { get; private set; } = null!;

    /// <summary>The application database, opened outside the pool so a restarted SQL Server leaves no broken connection behind.</summary>
    public string Database { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Bootstrap_AppHost>(TestContext.Current.CancellationToken);
        builder.Resources.Remove(builder.Resources.Single(resource => resource.Name == "web"));

        var sql = builder.Resources.OfType<SqlServerServerResource>().Single();
        foreach (var mount in sql.Annotations.OfType<ContainerMountAnnotation>().ToList())
            sql.Annotations.Remove(mount);
        builder.CreateResourceBuilder(sql).WithLifetime(ContainerLifetime.Session).WithDataVolume(_volume);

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
        Database = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(database) { Pooling = false }.ConnectionString;
    }

    public async Task RunAsync(string resource, string command, InteractionInputCollection? arguments = null)
    {
        var result = await App.ResourceCommands.ExecuteCommandAsync(resource, command, arguments ?? new InteractionInputCollection([]), TestContext.Current.CancellationToken);
        Assert.True(result.Success, $"{resource} {command}: {result.Message}");
    }

    /// <summary>How many API log lines have arrived so far: pass it to <see cref="WaitForApiLogAsync"/> to look only at later lines.</summary>
    public int ApiLogMark => _apiLogs.Count;

    /// <summary>Waits until the API logs a line with the text, after the mark; throws a TimeoutException when it does not.</summary>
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
