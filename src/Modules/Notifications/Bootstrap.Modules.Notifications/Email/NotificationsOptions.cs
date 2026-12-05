namespace Bootstrap.Modules.Notifications.Email;

/// <summary>The <c>Notifications</c> configuration section.</summary>
internal sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    public string From { get; set; } = "bootstrap@bootstrap.test";

    public string AssigneeDomain { get; set; } = "bootstrap.test";
}
