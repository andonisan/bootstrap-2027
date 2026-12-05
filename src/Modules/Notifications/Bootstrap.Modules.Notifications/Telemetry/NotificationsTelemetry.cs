using System.Diagnostics;

namespace Bootstrap.Modules.Notifications.Telemetry;

/// <summary>
/// The spans the Notifications module promises. observability/telemetry-catalog.json lists them and the functional
/// tests prove they are emitted.
/// </summary>
internal static class NotificationsTelemetry
{
    // Named after the assembly: the service defaults listen to every "Bootstrap.*" source.
    public const string Name = "Bootstrap.Modules.Notifications";

    public const string MailSend = "notifications.mail.send";

    public static readonly ActivitySource Source = new(Name);

    /// <summary>A client span for one SMTP send, with the server but never the recipient.</summary>
    public static Activity? StartMailSend(string host, int port) =>
        Source.StartActivity(MailSend, ActivityKind.Client)?
            .SetTag("server.address", host)
            .SetTag("server.port", port);
}
