using Bootstrap.Modules.Notifications.Email;

namespace Bootstrap.UnitTests.Notifications;

public sealed class SmtpEndpointTests
{
    [Theory]
    [InlineData("Endpoint=smtp://localhost:1025", "localhost", 1025)]
    [InlineData("endpoint=smtp://mailpit:2525;Other=1", "mailpit", 2525)]
    [InlineData("smtp://127.0.0.1:31025", "127.0.0.1", 31025)]
    public void The_host_and_port_come_from_the_connection_string(string connectionString, string host, int port)
    {
        Assert.Equal(new SmtpEndpoint(host, port), SmtpEndpoint.Parse(connectionString));
    }

    [Theory]
    [InlineData("Endpoint=http://localhost:1025")]
    [InlineData("Host=localhost;Port=1025")]
    [InlineData("smtp://localhost")]
    [InlineData("localhost:1025")]
    public void Anything_else_is_refused(string connectionString)
    {
        var error = Assert.Throws<FormatException>(() => SmtpEndpoint.Parse(connectionString));

        Assert.Equal("ConnectionStrings:mailpit is not an smtp://host:port endpoint.", error.Message);
    }
}
