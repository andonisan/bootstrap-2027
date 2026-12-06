using System.Net.Mail;
using Bootstrap.Modules.Notifications.Mail;
using Bootstrap.UnitTests.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Polly.CircuitBreaker;

namespace Bootstrap.UnitTests.Notifications;

public sealed class CircuitBreakingMailSenderTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));
    private readonly Server _server = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly CircuitBreakingMailSender _sender;

    public CircuitBreakingMailSenderTests() => _sender = new(
        _server,
        Options.Create(new NotificationsOptions { BreakAfterFailures = 3, BreakDuration = TimeSpan.FromSeconds(30) }),
        _clock,
        new Logger<CircuitBreakingMailSender>(new LoggerFactory([_logs])));

    private Task SendAsync() => _sender.SendAsync("ana@bootstrap.test", "Hi", "Hello", TestContext.Current.CancellationToken);

    [Fact]
    public async Task After_three_timeouts_in_a_row_a_send_fails_at_once_without_calling_the_server()
    {
        _server.Failure = new TimeoutException("down");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await Assert.ThrowsAsync<TimeoutException>(SendAsync);
        }

        await Assert.ThrowsAsync<BrokenCircuitException>(SendAsync);
        Assert.Equal(3, _server.Calls);
        var opened = Assert.Single(_logs.Entries);
        Assert.Equal((LogLevel.Warning, "The SMTP circuit opened: sends fail at once for 00:00:30"), (opened.Level, opened.Message));
    }

    [Fact]
    public async Task After_the_break_one_send_tries_the_server_and_a_success_closes_the_circuit()
    {
        _server.Failure = new SmtpException("down");
        for (var attempt = 0; attempt < 3; attempt++)
        {
            await Assert.ThrowsAsync<SmtpException>(SendAsync);
        }

        _clock.Advance(TimeSpan.FromSeconds(29));
        await Assert.ThrowsAsync<BrokenCircuitException>(SendAsync);

        _clock.Advance(TimeSpan.FromSeconds(1));
        _server.Failure = null;
        await SendAsync();
        await SendAsync();
        Assert.Equal(5, _server.Calls);
        Assert.Equal(
            [(LogLevel.Warning, "The SMTP circuit opened: sends fail at once for 00:00:30"), (LogLevel.Information, "The SMTP circuit closed: sends go to the server again")],
            _logs.Entries.Select(entry => (entry.Level, entry.Message)));
    }

    [Fact]
    public async Task A_refused_recipient_is_not_the_server_failing()
    {
        _server.Failure = new SmtpFailedRecipientException("no such mailbox");
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await Assert.ThrowsAsync<SmtpFailedRecipientException>(SendAsync);
        }

        Assert.Equal(4, _server.Calls);
    }

    [Fact]
    public async Task One_success_among_the_failures_keeps_the_circuit_closed()
    {
        _server.Failure = new IOException("reset");
        await Assert.ThrowsAsync<IOException>(SendAsync);
        await Assert.ThrowsAsync<IOException>(SendAsync);
        _server.Failure = null;
        await SendAsync();
        _server.Failure = new IOException("reset");
        await Assert.ThrowsAsync<IOException>(SendAsync);
        await Assert.ThrowsAsync<IOException>(SendAsync);

        await Assert.ThrowsAsync<IOException>(SendAsync);
        Assert.Equal(6, _server.Calls);
    }

    [Fact]
    public void The_circuit_opens_after_five_failures_for_thirty_seconds_by_default()
    {
        var options = new NotificationsOptions();

        Assert.Equal(5, options.BreakAfterFailures);
        Assert.Equal(TimeSpan.FromSeconds(30), options.BreakDuration);
    }

    private sealed class Server : IMailSender
    {
        public Exception? Failure { get; set; }

        public int Calls { get; private set; }

        public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
        {
            Calls++;
            return Failure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
        }
    }
}
