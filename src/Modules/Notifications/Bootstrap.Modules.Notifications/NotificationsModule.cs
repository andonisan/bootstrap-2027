using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.Options;
using Bootstrap.Modules.Notifications.Mail;
using Bootstrap.Modules.Notifications.Handlers;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Notifications;

public sealed class NotificationsModule : IModule
{
    public string Name => "Notifications";

    public void Add(IHostApplicationBuilder builder)
    {
        builder.AddNotificationsPersistence();

        var smtp = builder.Configuration.GetConnectionString(SmtpEndpoint.ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{SmtpEndpoint.ConnectionName} is not set; aspire start sets it.");
        builder.Services.AddOptions<NotificationsOptions>().BindConfiguration(NotificationsOptions.Section).ValidateWith(new NotificationsOptionsValidator()).ValidateOnStart();
        builder.Services.AddSingleton(SmtpEndpoint.Parse(smtp));
        builder.Services.AddSingleton<SmtpMailSender>();
        // One circuit for the module: a singleton, so every handler sees the same state.
        builder.Services.AddSingleton<IMailSender>(services => ActivatorUtilities.CreateInstance<CircuitBreakingMailSender>(services, services.GetRequiredService<SmtpMailSender>()));

        builder.Services
            .AddIntegrationEventHandler<Assignment, NotifyAssignee>()
            .AddIntegrationEventHandler<Completion, NotifyAssignee>()
            .AddIntegrationEventHandler<DueSoonNotice, NotifyAssignee>()
            .AddIntegrationEventHandler<OverdueNotice, NotifyAssignee>()
            .AddMessageRetention<NotificationsDbContext>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // No HTTP API: the module only reacts to events.
    }

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        NotificationsPersistence.MigrateAsync(services, cancellationToken);

    public Task SeedDevelopmentAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
