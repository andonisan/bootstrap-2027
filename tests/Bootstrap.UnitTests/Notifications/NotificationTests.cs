using Bootstrap.Modules.Notifications.Domain;

namespace Bootstrap.UnitTests.Notifications;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid MessageId = Guid.CreateVersion7(Now);

    [Fact]
    public void An_assignment_says_what_and_when_it_is_due()
    {
        var notification = Notification.ItemAssigned(MessageId, "ana@bootstrap.test", "Book the van", new DateOnly(2027, 3, 4), Now);

        Assert.Equal("ana@bootstrap.test", notification.Recipient);
        Assert.Equal("Assigned to you: Book the van", notification.Subject);
        Assert.Equal("The item \"Book the van\" is now assigned to you. It is due on March 4, 2027.", notification.Body);
        Assert.Equal(MessageId, notification.MessageId);
        Assert.Equal(Now, notification.SentAt);
        Assert.NotEqual(Guid.Empty, notification.Id);
        Assert.NotEqual(MessageId, notification.Id);
    }

    [Fact]
    public void An_assignment_without_a_due_date_does_not_mention_one()
    {
        var notification = Notification.ItemAssigned(MessageId, "ana@bootstrap.test", "Book the van", null, Now);

        Assert.Equal("The item \"Book the van\" is now assigned to you.", notification.Body);
    }

    [Fact]
    public void A_completion_says_the_item_is_done()
    {
        var notification = Notification.ItemCompleted(MessageId, "ana@bootstrap.test", "Book the van", Now);

        Assert.Equal("Done: Book the van", notification.Subject);
        Assert.Equal("The item \"Book the van\", assigned to you, is done.", notification.Body);
    }

    [Fact]
    public void A_subject_longer_than_the_column_is_cut_with_an_ellipsis()
    {
        var title = new string('t', Notification.SubjectMaxLength);

        var subject = Notification.ItemCompleted(MessageId, "ana@bootstrap.test", title, Now).Subject;

        Assert.Equal(Notification.SubjectMaxLength, subject.Length);
        Assert.EndsWith("t…", subject, StringComparison.Ordinal);
    }

    [Fact]
    public void A_subject_that_fits_is_kept_whole()
    {
        var title = new string('t', Notification.SubjectMaxLength - "Done: ".Length);

        Assert.Equal($"Done: {title}", Notification.ItemCompleted(MessageId, "ana@bootstrap.test", title, Now).Subject);
    }
}
