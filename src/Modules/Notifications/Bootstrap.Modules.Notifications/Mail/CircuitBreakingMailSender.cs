using System.Net.Mail;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;

namespace Bootstrap.Modules.Notifications.Mail;

internal sealed partial class CircuitBreakingMailSender : IMailSender
{
    private const double OnlyWhenEverySendFailed = 1.0;

    private readonly IMailSender _inner;
    private readonly ResiliencePipeline _pipeline;

    public CircuitBreakingMailSender(IMailSender inner, IOptions<NotificationsOptions> options, TimeProvider clock, ILogger<CircuitBreakingMailSender> logger)
    {
        _inner = inner;
        var settings = options.Value;
        _pipeline = new ResiliencePipelineBuilder { TimeProvider = clock }
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions
            {
                FailureRatio = OnlyWhenEverySendFailed,
                MinimumThroughput = settings.BreakAfterFailures,
                SamplingDuration = TimeSpan.FromMinutes(1),
                BreakDuration = settings.BreakDuration,
                ShouldHandle = new PredicateBuilder()
                    .Handle<TimeoutException>()
                    .Handle<IOException>()
                    .Handle<SocketException>()
                    .Handle<SmtpException>(error => error is not SmtpFailedRecipientException),
                OnOpened = opened =>
                {
                    LogOpened(logger, opened.BreakDuration);
                    return ValueTask.CompletedTask;
                },
                OnClosed = _ =>
                {
                    LogClosed(logger);
                    return ValueTask.CompletedTask;
                },
            })
            .Build();
    }

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken) =>
        _pipeline.ExecuteAsync(
            static (state, token) => new ValueTask(state.Inner.SendAsync(state.To, state.Subject, state.Body, token)),
            (Inner: _inner, To: to, Subject: subject, Body: body),
            cancellationToken).AsTask();

    [LoggerMessage(Level = LogLevel.Warning, Message = "The SMTP circuit opened: sends fail at once for {BreakDuration}")]
    private static partial void LogOpened(ILogger logger, TimeSpan breakDuration);

    [LoggerMessage(Level = LogLevel.Information, Message = "The SMTP circuit closed: sends go to the server again")]
    private static partial void LogClosed(ILogger logger);
}
