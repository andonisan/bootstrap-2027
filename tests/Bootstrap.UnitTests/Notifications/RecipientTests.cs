using Bootstrap.Modules.Notifications.Domain;

namespace Bootstrap.UnitTests.Notifications;

public sealed class RecipientTests
{
    [Theory]
    [InlineData("ana", "ana@bootstrap.test")]
    [InlineData(" ana ", "ana@bootstrap.test")]
    [InlineData("ana@example.com", "ana@example.com")]
    [InlineData(" bea@example.com ", "bea@example.com")]
    public void A_user_name_gets_the_domain_and_an_address_stays_as_it_is(string assignee, string expected)
    {
        var recipient = Recipient.FromAssignee(assignee, "bootstrap.test");

        Assert.Equal(expected, recipient?.Value);
        Assert.Equal(expected, recipient?.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ana maria")]
    [InlineData("ana@")]
    [InlineData("Ana <ana@example.com>")]
    public void Nobody_or_something_that_is_not_an_address_gets_no_mail(string? assignee)
    {
        Assert.Null(Recipient.FromAssignee(assignee, "bootstrap.test"));
    }

    [Fact]
    public void An_address_longer_than_the_column_gets_no_mail()
    {
        var domain = $"{new string('d', 63)}.{new string('e', 63)}.{new string('f', 63)}.{new string('g', 51)}";

        Assert.Equal(Recipient.MaxLength, $"{new string('a', 10)}@{domain}".Length);
        Assert.Null(Recipient.FromAssignee(new string('a', 11), domain));
        Assert.NotNull(Recipient.FromAssignee(new string('a', 10), domain));
    }
}
