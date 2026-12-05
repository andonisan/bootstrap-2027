namespace Bootstrap.Modules.Notifications.Mail;

internal interface IMailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken);
}
