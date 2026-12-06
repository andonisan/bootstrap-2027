using System.Diagnostics;

namespace Bootstrap.Modules.Notifications.Telemetry;

internal static class NotificationsTelemetry
{
    public const string Name = "Bootstrap.Modules.Notifications";

    public const string MailSend = "notifications.mail.send";

    public static readonly ActivitySource Source = new(Name);

    public static Activity? StartMailSend(string host, int port) =>
        Source.StartActivity(MailSend, ActivityKind.Client)?
            .SetTag("server.address", host)
            .SetTag("server.port", port);
}
