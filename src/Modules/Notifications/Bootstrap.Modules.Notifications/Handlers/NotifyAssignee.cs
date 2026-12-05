using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications.Domain;
using Bootstrap.Modules.Notifications.Email;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bootstrap.Modules.Notifications.Handlers;

/// <summary>
/// Mails an item's assignee when the item is assigned to them and when it is done. The inbox makes a
/// redelivered event a no-op. The mail goes out before the inbox row is saved, so a crash between the two
/// sends it again on the next attempt: at least once, never zero times.
/// </summary>
internal sealed class NotifyAssignee(NotificationsDbContext db, IEmailSender email, TimeProvider clock, IOptions<NotificationsOptions> options)
    : IIntegrationEventHandler<TodoItemAssigned>, IIntegrationEventHandler<TodoItemCompleted>
{
    public const string Name = nameof(NotifyAssignee);

    public Task HandleAsync(TodoItemAssigned integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, now) => Notification.ItemAssigned(integrationEvent.Id, recipient, integrationEvent.Title, integrationEvent.DueDate, now),
            cancellationToken);

    public Task HandleAsync(TodoItemCompleted integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, now) => Notification.ItemCompleted(integrationEvent.Id, recipient, integrationEvent.Title, now),
            cancellationToken);

    private async Task NotifyAsync(
        IIntegrationEvent integrationEvent, string? assignee, Func<string, DateTimeOffset, Notification> compose, CancellationToken cancellationToken)
    {
        if (await db.Inbox.AnyAsync(message => message.MessageId == integrationEvent.Id && message.Handler == Name, cancellationToken))
            return;

        var now = clock.GetUtcNow();
        if (Recipient.FromAssignee(assignee, options.Value.AssigneeDomain) is { } recipient)
        {
            var notification = compose(recipient, now);
            await email.SendAsync(notification.Recipient, notification.Subject, notification.Body, cancellationToken);
            db.Notifications.Add(notification);
        }

        db.Inbox.Add(new InboxMessage(integrationEvent.Id, Name, now));
        await db.SaveChangesAsync(cancellationToken);
    }
}
