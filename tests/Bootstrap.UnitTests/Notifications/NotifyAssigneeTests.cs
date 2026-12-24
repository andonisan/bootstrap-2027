using Bootstrap.Modules.Notifications.Mail;
using Bootstrap.Modules.Notifications.Handlers;
using Bootstrap.Modules.Notifications.Persistence;
using Bootstrap.Modules.Todos.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.Notifications;

[Trait("Size", "medium")]
public sealed class NotifyAssigneeTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly TestDatabase _database;
    private readonly FakeMailSender _mail = new();
    private readonly NotificationsDbContext _db;
    private readonly NotifyAssignee _handler;

    public NotifyAssigneeTests(TestDatabase database)
    {
        _database = database;
        _db = NewContext();
        _handler = new NotifyAssignee(_db, _mail, new Messaging.Clock(Now), Options.Create(new NotificationsOptions()));
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private NotificationsDbContext NewContext() =>
        new(_database.Options<NotificationsDbContext>());

    public async ValueTask InitializeAsync() => await _database.ResetAsync(NewContext());

    private static Assignment Assigned(string assignee = "ana") =>
        new(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), Guid.NewGuid(), "Book the van", assignee, null);

    private sealed class FakeMailSender : IMailSender
    {
        public List<(string To, string Subject)> Sent { get; } = [];

        public bool Down { get; set; }

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
        {
            if (Down)
                throw new InvalidOperationException("The mail server is down.");
            Sent.Add((to, subject));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task An_assignment_mails_the_assignee_and_records_the_mail_and_the_message()
    {
        var assigned = Assigned();

        await _handler.HandleAsync(assigned, Ct);

        Assert.Equal([("ana@bootstrap.test", "Assigned to you: Book the van")], _mail.Sent);
        await using var db = NewContext();
        var notification = await db.Notifications.SingleAsync(Ct);
        Assert.Equal(assigned.Id, notification.MessageId.Value);
        Assert.Equal(Now, notification.SentAt.Value);
        var inbox = await db.Inbox.SingleAsync(Ct);
        Assert.Equal((assigned.Id, NotifyAssignee.Name, Now), (inbox.MessageId, inbox.Handler, inbox.ProcessedAt));
    }

    [Fact]
    public async Task A_redelivered_event_sends_nothing_more()
    {
        var assigned = Assigned();

        await _handler.HandleAsync(assigned, Ct);
        await _handler.HandleAsync(assigned, Ct);
        await _handler.HandleAsync(assigned with { }, Ct);

        Assert.Single(_mail.Sent);
        await using var db = NewContext();
        Assert.Equal(1, await db.Notifications.CountAsync(Ct));
        Assert.Equal(1, await db.Inbox.CountAsync(Ct));
    }

    [Fact]
    public async Task Another_event_for_the_same_item_is_a_new_mail()
    {
        await _handler.HandleAsync(Assigned(), Ct);
        await _handler.HandleAsync(new Completion(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), Guid.NewGuid(), "Book the van", "ana@example.com"), Ct);

        Assert.Equal([("ana@bootstrap.test", "Assigned to you: Book the van"), ("ana@example.com", "Done: Book the van")], _mail.Sent);
    }

    [Fact]
    public async Task A_nudge_mails_the_assignee_once()
    {
        var nudge = new Nudge(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), Guid.NewGuid(), "Pay the rent", "ana", new DateOnly(2027, 3, 2));

        await _handler.HandleAsync(nudge, Ct);
        await _handler.HandleAsync(nudge, Ct);

        Assert.Equal([("ana@bootstrap.test", "A nudge: Pay the rent")], _mail.Sent);
    }

    [Fact]
    public async Task Due_soon_and_overdue_notices_mail_the_assignee_once_each()
    {
        var item = Guid.NewGuid();
        var soon = new DueSoonNotice(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), item, "Pay the rent", "ana", new DateOnly(2027, 3, 2));
        var overdue = new OverdueNotice(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), item, "Pay the rent", "ana", new DateOnly(2027, 3, 2));

        await _handler.HandleAsync(soon, Ct);
        await _handler.HandleAsync(overdue, Ct);
        await _handler.HandleAsync(overdue, Ct);

        Assert.Equal([("ana@bootstrap.test", "Due soon: Pay the rent"), ("ana@bootstrap.test", "Overdue: Pay the rent")], _mail.Sent);
        await using var db = NewContext();
        var bodies = await db.Notifications.OrderBy(notification => notification.Subject).Select(notification => notification.Body).ToListAsync(Ct);
        Assert.Equal(["The item \"Pay the rent\", assigned to you, is due on March 2, 2027.", "The item \"Pay the rent\", assigned to you, was due on March 2, 2027 and is not done."], bodies.Select(body => body.Value));
        Assert.Equal(new[] { soon.Id, overdue.Id }.Order(), (await db.Notifications.Select(notification => notification.MessageId).ToListAsync(Ct)).Select(id => id.Value).Order());
    }

    [Fact]
    public async Task A_completion_without_an_assignee_is_recorded_without_mail()
    {
        var completed = new Completion(Guid.CreateVersion7(Now), Now, Guid.NewGuid(), Guid.NewGuid(), "Book the van", null);

        await _handler.HandleAsync(completed, Ct);

        Assert.Empty(_mail.Sent);
        await using var db = NewContext();
        Assert.Empty(await db.Notifications.ToListAsync(Ct));
        Assert.Equal(completed.Id, (await db.Inbox.SingleAsync(Ct)).MessageId);
    }

    [Fact]
    public async Task A_mail_that_cannot_be_sent_leaves_the_message_unhandled_for_the_retry()
    {
        var assigned = Assigned();
        _mail.Down = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _handler.HandleAsync(assigned, Ct));
        _mail.Down = false;
        await new NotifyAssignee(NewContext(), _mail, new Messaging.Clock(Now), Options.Create(new NotificationsOptions())).HandleAsync(assigned, Ct);

        Assert.Single(_mail.Sent);
        await using var db = NewContext();
        Assert.Equal(1, await db.Inbox.CountAsync(Ct));
    }

    [Fact]
    public void The_defaults_send_from_and_to_the_bootstrap_test_domain()
    {
        var defaults = new NotificationsOptions();

        Assert.Equal("bootstrap@bootstrap.test", defaults.From);
        Assert.Equal("bootstrap.test", defaults.AssigneeDomain);
        Assert.Equal("Notifications", NotificationsOptions.Section);
    }

    public ValueTask DisposeAsync() => _db.DisposeAsync();
}
