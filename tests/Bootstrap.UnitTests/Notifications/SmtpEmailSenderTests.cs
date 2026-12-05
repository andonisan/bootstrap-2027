using System.Net;
using System.Net.Sockets;
using Bootstrap.Modules.Notifications.Email;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.Notifications;

public sealed class SmtpEmailSenderTests : IDisposable
{
    // A server that takes the connection and never answers, like a paused Mailpit.
    private readonly TcpListener _silent = new(IPAddress.Loopback, 0);

    public SmtpEmailSenderTests() => _silent.Start();

    private SmtpEmailSender Sender(TimeSpan timeout) => new(
        new SmtpEndpoint("127.0.0.1", ((IPEndPoint)_silent.LocalEndpoint).Port),
        Options.Create(new NotificationsOptions { SendTimeout = timeout }));

    [Fact]
    public async Task A_server_that_does_not_answer_is_a_timeout_after_the_send_timeout()
    {
        var started = TimeProvider.System.GetTimestamp();

        var error = await Assert.ThrowsAsync<TimeoutException>(() =>
            Sender(TimeSpan.FromMilliseconds(300)).SendAsync("ana@bootstrap.test", "Hi", "Hello", TestContext.Current.CancellationToken));

        var elapsed = TimeProvider.System.GetElapsedTime(started);
        Assert.InRange(elapsed, TimeSpan.FromMilliseconds(250), TimeSpan.FromSeconds(10));
        Assert.Equal($"The SMTP server 127.0.0.1:{((IPEndPoint)_silent.LocalEndpoint).Port} did not take the mail within 0.3 s.", error.Message);
        Assert.IsType<OperationCanceledException>(error.InnerException, exactMatch: false);
    }

    [Fact]
    public async Task A_send_cancelled_by_the_caller_is_a_cancellation_not_a_timeout()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        stop.CancelAfter(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Sender(TimeSpan.FromMinutes(1)).SendAsync("ana@bootstrap.test", "Hi", "Hello", stop.Token));
    }

    [Fact]
    public void The_default_send_timeout_is_ten_seconds() =>
        Assert.Equal(TimeSpan.FromSeconds(10), new NotificationsOptions().SendTimeout);

    public void Dispose() => _silent.Dispose();
}
