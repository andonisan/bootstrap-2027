using System.ComponentModel;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Notifications.Domain;
using Bootstrap.Modules.Notifications.Mail;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bootstrap.Modules.Notifications.Handlers;

[Description("Mails an item's assignee when the item is assigned to them, when it is due soon, when it is overdue, when someone nudges them and when it is done. The inbox makes a redelivered event a no-op. The mail goes out before the inbox row is saved, so a crash between the two sends it again on the next attempt: at least once, never zero times.")]
internal sealed class NotifyAssignee(NotificationsDbContext db, IMailSender mail, TimeProvider clock, IOptions<NotificationsOptions> options)
    : IIntegrationEventHandler<Assignment>, IIntegrationEventHandler<Completion>, IIntegrationEventHandler<DueSoonNotice>, IIntegrationEventHandler<OverdueNotice>, IIntegrationEventHandler<Nudge>
{
    public const string Name = nameof(NotifyAssignee);

    public Task HandleAsync(Assignment integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, sentAt) => Notification.ItemAssigned(MessageId.From(integrationEvent.Id), recipient, new ItemMention(integrationEvent.Title, integrationEvent.DueDate), sentAt),
            cancellationToken);

    public Task HandleAsync(Completion integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, sentAt) => Notification.ItemCompleted(MessageId.From(integrationEvent.Id), recipient, new ItemMention(integrationEvent.Title, null), sentAt),
            cancellationToken);

    public Task HandleAsync(DueSoonNotice integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, sentAt) => Notification.ItemDueSoon(MessageId.From(integrationEvent.Id), recipient, new DueMention(integrationEvent.Title, integrationEvent.DueDate), sentAt),
            cancellationToken);

    public Task HandleAsync(OverdueNotice integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, sentAt) => Notification.ItemOverdue(MessageId.From(integrationEvent.Id), recipient, new DueMention(integrationEvent.Title, integrationEvent.DueDate), sentAt),
            cancellationToken);

    public Task HandleAsync(Nudge integrationEvent, CancellationToken cancellationToken) =>
        NotifyAsync(integrationEvent, integrationEvent.Assignee,
            (recipient, sentAt) => Notification.ItemNudged(MessageId.From(integrationEvent.Id), recipient, new DueMention(integrationEvent.Title, integrationEvent.DueDate), sentAt),
            cancellationToken);

    private async Task NotifyAsync(
        IIntegrationEvent integrationEvent, string? assignee, Func<Recipient, SentAt, Notification> compose, CancellationToken cancellationToken)
    {
        if (await db.Inbox.AnyAsync(message => message.MessageId == integrationEvent.Id && message.Handler == Name, cancellationToken))
            return;

        var now = SentAt.Now(clock);
        if (Recipient.FromAssignee(assignee, options.Value.AssigneeDomain) is { } recipient)
        {
            var notification = compose(recipient, now);
            await mail.SendAsync(notification.Recipient.Value, notification.Subject.Value, notification.Body.Value, cancellationToken);
            db.Notifications.Add(notification);
        }

        db.Inbox.Add(new InboxMessage(integrationEvent.Id, Name, now.Value));
        await db.SaveChangesAsync(cancellationToken);
    }
}
