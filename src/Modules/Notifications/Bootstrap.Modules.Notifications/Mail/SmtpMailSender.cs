using System.Diagnostics;
using System.Globalization;
using System.Net.Mail;
using Bootstrap.Modules.Notifications.Telemetry;
using Microsoft.Extensions.Options;

namespace Bootstrap.Modules.Notifications.Mail;

internal sealed class SmtpMailSender(SmtpEndpoint endpoint, IOptions<NotificationsOptions> options) : IMailSender
{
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
