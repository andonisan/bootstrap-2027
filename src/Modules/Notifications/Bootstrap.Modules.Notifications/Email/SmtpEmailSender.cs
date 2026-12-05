using System.Diagnostics;
using System.Globalization;
using System.Net.Mail;
using Bootstrap.Modules.Notifications.Telemetry;
using Microsoft.Extensions.Options;

namespace Bootstrap.Modules.Notifications.Email;

/// <summary>Sends plain-text mail over SMTP with System.Net.Mail: docs/decisions/2026-12-05-mail-through-mailpit.md says why.</summary>
internal sealed class SmtpEmailSender(SmtpEndpoint endpoint, IOptions<NotificationsOptions> options) : IEmailSender
{
    /// <summary>
    /// A send gives up after <see cref="NotificationsOptions.SendTimeout"/> with a <see cref="TimeoutException"/>, which the
    /// outbox retries. <c>SmtpClient.Timeout</c> only bounds the synchronous Send, so the send's cancellation does it here:
    /// without it, a server that keeps the connection but never answers (a paused Mailpit) holds the outbox dispatcher.
    /// </summary>
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var activity = NotificationsTelemetry.StartMailSend(endpoint.Host, endpoint.Port);
        using var client = new SmtpClient(endpoint.Host, endpoint.Port);
        using var message = new MailMessage(settings.From, to, subject, body);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(settings.SendTimeout);
        try
        {
            await client.SendMailAsync(message, deadline.Token);
        }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            activity?.SetStatus(ActivityStatusCode.Error, "timeout").SetTag("error.type", typeof(TimeoutException).FullName);
            throw new TimeoutException(
                string.Create(CultureInfo.InvariantCulture, $"The SMTP server {endpoint.Host}:{endpoint.Port} did not take the mail within {settings.SendTimeout.TotalSeconds:0.###} s."),
                error);
        }
    }
}
