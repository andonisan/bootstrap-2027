using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications;
using Bootstrap.UnitTests.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.BuildingBlocks;

/// <summary>A wrong setting stops the app when it starts (OPT001), not at the first use of the option.</summary>
public sealed class OptionsOnStartTests
{
    private static ServiceProvider Outbox(params KeyValuePair<string, string?>[] settings)
    {
        var database = Guid.NewGuid().ToString();
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddDbContext<MessagingDbContext>(options => options.UseInMemoryDatabase(database))
            .AddOutbox<MessagingDbContext>()
            .BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_defaults_pass()
    {
        await using var services = Outbox();

        await services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(Ct);
    }

    [Theory]
    [InlineData("Outbox:BatchSize", "0", "BatchSize")]
    [InlineData("Outbox:MaxAttempts", "0", "MaxAttempts")]
    [InlineData("Outbox:PollInterval", "00:00:00", "PollInterval")]
    [InlineData("Outbox:RetryMaxDelay", "2.00:00:00", "RetryMaxDelay")]
    [InlineData("MessageRetention:Retention", "00:00:00", "Retention")]
    [InlineData("MessageRetention:PurgeInterval", "2.00:00:00", "PurgeInterval")]
    [InlineData("MessageRetention:BatchSize", "0", "BatchSize")]
    public async Task A_setting_out_of_its_range_fails_at_startup(string key, string value, string field)
    {
        await using var services = Outbox(new KeyValuePair<string, string?>(key, value));

        var failure = await Assert.ThrowsAsync<OptionsValidationException>(() => services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(Ct));

        Assert.Contains(failure.Failures, message => message.Contains(field, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Notifications:From", "not an address")]
    [InlineData("Notifications:AssigneeDomain", "a domain with spaces")]
    [InlineData("Notifications:SendTimeout", "00:00:00")]
    public async Task A_wrong_notifications_setting_fails_at_startup(string key, string value)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection([
            new("ConnectionStrings:bootstrap", "Server=unused;Database=unused"),
            new("ConnectionStrings:mailpit", "Endpoint=smtp://unused:1025"),
            new(key, value),
        ]);
        new NotificationsModule().Add(builder);
        using var host = builder.Build();

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.Services.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(Ct));
    }
}
