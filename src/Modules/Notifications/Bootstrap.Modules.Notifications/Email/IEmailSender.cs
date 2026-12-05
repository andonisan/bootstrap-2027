namespace Bootstrap.Modules.Notifications.Email;

internal interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken);
}
