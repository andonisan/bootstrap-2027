using Bootstrap.Modules.Notifications.Domain;
using Microsoft.Extensions.Time.Testing;

namespace Bootstrap.UnitTests.Notifications;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly MessageId Message = MessageId.From(Guid.CreateVersion7(Now));
    private static readonly Recipient Ana = Recipient.FromAssignee("ana", "bootstrap.test")!.Value;
    private static readonly SentAt Sent = SentAt.Now(new FakeTimeProvider(Now));

    [Fact]
    public void An_assignment_says_what_and_when_it_is_due()
    {
        var notification = Notification.ItemAssigned(Message, Ana, new ItemMention("Book the van", new DateOnly(2027, 3, 4)), Sent);

        Assert.Equal("ana@bootstrap.test", notification.Recipient.Value);
        Assert.Equal("Assigned to you: Book the van", notification.Subject.Value);
        Assert.Equal("The item \"Book the van\" is now assigned to you. It is due on March 4, 2027.", notification.Body.Value);
        Assert.Equal(Message, notification.MessageId);
        Assert.Equal(Now, notification.SentAt.Value);
        Assert.Equal(7, notification.Id.Value.Version);
        Assert.NotEqual(Message.Value, notification.Id.Value);
    }

    [Fact]
    public void An_assignment_without_a_due_date_does_not_mention_one()
    {
        var notification = Notification.ItemAssigned(Message, Ana, new ItemMention("Book the van", null), Sent);

        Assert.Equal("The item \"Book the van\" is now assigned to you.", notification.Body.Value);
    }

    [Fact]
    public void A_due_date_notice_says_when_the_item_is_due()
    {
        var item = new DueMention("Pay the rent", new DateOnly(2027, 3, 2));

        var soon = Notification.ItemDueSoon(Message, Ana, item, Sent);
        var overdue = Notification.ItemOverdue(Message, Ana, item, Sent);

        Assert.Equal(("Due soon: Pay the rent", "The item \"Pay the rent\", assigned to you, is due on March 2, 2027."), (soon.Subject.Value, soon.Body.Value));
        Assert.Equal(("Overdue: Pay the rent", "The item \"Pay the rent\", assigned to you, was due on March 2, 2027 and is not done."), (overdue.Subject.Value, overdue.Body.Value));
        Assert.Equal((Message, Ana, Now), (overdue.MessageId, overdue.Recipient, overdue.SentAt.Value));
        Assert.Equal((Message, Ana, Now), (soon.MessageId, soon.Recipient, soon.SentAt.Value));
    }

    [Fact]
    public void A_nudge_says_that_someone_is_waiting()
    {
        var nudge = Notification.ItemNudged(Message, Ana, new DueMention("Pay the rent", new DateOnly(2027, 3, 2)), Sent);

        Assert.Equal(("A nudge: Pay the rent", "Someone is waiting for the item \"Pay the rent\", assigned to you. It was due on March 2, 2027."), (nudge.Subject.Value, nudge.Body.Value));
        Assert.Equal((Message, Ana, Now), (nudge.MessageId, nudge.Recipient, nudge.SentAt.Value));
    }

    [Fact]
    public void A_completion_says_the_item_is_done()
    {
        var notification = Notification.ItemCompleted(Message, Ana, new ItemMention("Book the van", null), Sent);

        Assert.Equal("Done: Book the van", notification.Subject.Value);
        Assert.Equal("The item \"Book the van\", assigned to you, is done.", notification.Body.Value);
        Assert.Equal("Done: Book the van", notification.Subject.ToString());
        Assert.Equal(notification.Body.Value, notification.Body.ToString());
    }

    [Fact]
    public void A_subject_longer_than_the_column_is_cut_with_an_ellipsis()
    {
        var subject = Subject.From(new string('t', Subject.MaxLength + 1)).Value;

        Assert.Equal(Subject.MaxLength, subject.Length);
        Assert.EndsWith("t…", subject, StringComparison.Ordinal);
    }

    [Fact]
    public void A_subject_that_fits_is_kept_whole()
    {
        var text = new string('t', Subject.MaxLength);

        Assert.Equal(text, Subject.From(text).Value);
    }
}
