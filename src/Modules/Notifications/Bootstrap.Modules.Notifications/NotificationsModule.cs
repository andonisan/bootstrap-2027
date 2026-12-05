using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.Modules.Notifications.Email;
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
        builder.Services.AddOptions<NotificationsOptions>().BindConfiguration(NotificationsOptions.Section);
        builder.Services.AddSingleton(SmtpEndpoint.Parse(smtp));
        builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

        builder.Services
            .AddIntegrationEventHandler<TodoItemAssigned, NotifyAssignee>()
            .AddIntegrationEventHandler<TodoItemCompleted, NotifyAssignee>()
            .AddMessageRetention<NotificationsDbContext>();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        // No HTTP API: the module only reacts to events.
    }

    public async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync(cancellationToken);
    }

    public Task SeedDevelopmentAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
