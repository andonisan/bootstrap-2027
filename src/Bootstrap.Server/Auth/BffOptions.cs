using FluentValidation;

namespace Bootstrap.Server.Auth;

/// <summary>The <c>Authentication:Oidc</c> section. The client secret comes from the AppHost's <c>bff-client-secret</c> parameter.</summary>
internal sealed class BffOptions
{
    public const string Section = "Authentication:Oidc";

    public string ServiceName { get; set; } = "keycloak";

    public string Realm { get; set; } = "bootstrap";

    /// <summary>The issuer outside the AppHost: required, and https, outside Development.</summary>
    public string? Authority { get; set; }

    public string ClientId { get; set; } = "bootstrap-bff";

    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>How long a session lasts without a request; each request moves its end.</summary>
    public TimeSpan SessionIdleTimeout { get; set; } = TimeSpan.FromHours(8);
}

internal sealed class BffOptionsValidator : AbstractValidator<BffOptions>
{
    public BffOptionsValidator(bool development)
    {
        RuleFor(options => options.ServiceName).NotEmpty();
        RuleFor(options => options.Realm).NotEmpty();
        RuleFor(options => options.ClientId).NotEmpty();
        RuleFor(options => options.ClientSecret).NotEmpty().WithMessage("The client secret is missing: the AppHost passes it as Authentication__Oidc__ClientSecret.");
        RuleFor(options => options.SessionIdleTimeout).InclusiveBetween(TimeSpan.FromMinutes(1), TimeSpan.FromDays(7));
        if (!development)
        {
            RuleFor(options => options.Authority)
                .Must(authority => Uri.TryCreate(authority, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
                .WithMessage("Outside Development the issuer is an https URL in Authentication:Oidc:Authority.");
        }
    }
}
