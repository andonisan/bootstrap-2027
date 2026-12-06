using FluentValidation;

namespace Bootstrap.Modules.Notifications.Mail;

internal sealed class NotificationsOptions
{
    public const string Section = "Notifications";

    public string From { get; set; } = "bootstrap@bootstrap.test";

    public string AssigneeDomain { get; set; } = "bootstrap.test";

    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(10);

    public int BreakAfterFailures { get; set; } = 5;

    public TimeSpan BreakDuration { get; set; } = TimeSpan.FromSeconds(30);
}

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
