using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace Bootstrap.Modules.Notifications.Email;

/// <summary>Sends plain-text mail over SMTP with System.Net.Mail: docs/decisions/2026-12-05-mail-through-mailpit.md says why.</summary>
internal sealed class SmtpEmailSender(SmtpEndpoint endpoint, IOptions<NotificationsOptions> options) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken)
    {
        using var client = new SmtpClient(endpoint.Host, endpoint.Port);
        using var message = new MailMessage(options.Value.From, to, subject, body);
        await client.SendMailAsync(message, cancellationToken);
    }
}
