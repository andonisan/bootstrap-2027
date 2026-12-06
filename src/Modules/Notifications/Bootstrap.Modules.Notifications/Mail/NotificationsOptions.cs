using FluentValidation;

namespace Bootstrap.Modules.Notifications.Mail;

/// <summary>The <c>Notifications</c> configuration section, checked when the app starts.</summary>
internal sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    public string From { get; set; } = "bootstrap@bootstrap.test";

    public string AssigneeDomain { get; set; } = "bootstrap.test";

    /// <summary>How long one mail may take to send, from the connection to the server's answer to the message.</summary>
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How many sends in a row, within a minute, fail before the circuit opens.</summary>
    public int BreakAfterFailures { get; set; } = 5;

    /// <summary>How long the circuit stays open before one send tries the server again.</summary>
    public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>The rules of <see cref="NotificationsOptions"/>, checked when the app starts.</summary>
internal sealed class NotificationsOptionsValidator : AbstractValidator<NotificationsOptions>
{
    public NotificationsOptionsValidator()
    {
        RuleFor(options => options.From).NotEmpty().EmailAddress();
        RuleFor(options => options.AssigneeDomain).NotEmpty().Matches("^[A-Za-z0-9.-]+$");
        RuleFor(options => options.SendTimeout).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(5));
        RuleFor(options => options.BreakAfterFailures).InclusiveBetween(2, 100);
        RuleFor(options => options.BreakDuration).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(10));
    }
}
