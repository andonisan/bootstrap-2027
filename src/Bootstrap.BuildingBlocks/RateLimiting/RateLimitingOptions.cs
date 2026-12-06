using FluentValidation;

namespace Bootstrap.BuildingBlocks.RateLimiting;

/// <summary>The limits of the <c>RateLimiting</c> section.</summary>
public sealed class RateLimitingOptions
{
    public const string Section = "RateLimiting";

    public int TokenLimit { get; set; } = 100;

    public int TokensPerPeriod { get; set; } = 20;

    public TimeSpan ReplenishmentPeriod { get; set; } = TimeSpan.FromSeconds(1);

    public int SensitivePermitLimit { get; set; } = 10;

    public TimeSpan SensitiveWindow { get; set; } = TimeSpan.FromMinutes(1);

    public int SensitiveSegments { get; set; } = 6;
}

internal sealed class RateLimitingOptionsValidator : AbstractValidator<RateLimitingOptions>
{
    public RateLimitingOptionsValidator()
    {
        RuleFor(options => options.TokenLimit).InclusiveBetween(1, 100_000);
        RuleFor(options => options.TokensPerPeriod).InclusiveBetween(1, 100_000);
        RuleFor(options => options.ReplenishmentPeriod).InclusiveBetween(TimeSpan.FromMilliseconds(1), TimeSpan.FromHours(1));
        RuleFor(options => options.SensitivePermitLimit).InclusiveBetween(1, 100_000);
        RuleFor(options => options.SensitiveWindow).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromHours(1));
        RuleFor(options => options.SensitiveSegments).InclusiveBetween(1, 60);
    }
}
