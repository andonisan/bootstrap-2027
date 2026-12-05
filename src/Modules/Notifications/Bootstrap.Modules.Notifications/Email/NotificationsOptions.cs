namespace Bootstrap.Modules.Notifications.Email;

/// <summary>The <c>Notifications</c> configuration section.</summary>
internal sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    public string From { get; set; } = "bootstrap@bootstrap.test";

    public string AssigneeDomain { get; set; } = "bootstrap.test";

    /// <summary>How long one mail may take to send, from the connection to the server's answer to the message.</summary>
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);
}
