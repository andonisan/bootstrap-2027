using System.ComponentModel.DataAnnotations;

namespace Bootstrap.Modules.Notifications.Mail;

/// <summary>The <c>Notifications</c> configuration section, checked when the app starts.</summary>
internal sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    [Required, EmailAddress]
    public string From { get; set; } = "bootstrap@bootstrap.test";

    [Required, RegularExpression(@"^[A-Za-z0-9.-]+$")]
    public string AssigneeDomain { get; set; } = "bootstrap.test";

    /// <summary>How long one mail may take to send, from the connection to the server's answer to the message.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:05:00")]
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
