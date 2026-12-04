using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal static class Text
{
    public static string Required(string? value, int maxLength, string rule, string label)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new DomainRuleException(rule, $"The {label} is required.");
        return Bounded(trimmed, maxLength, rule, label);
    }

    public static string? Optional(string? value, int maxLength, string rule, string label)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : Bounded(trimmed, maxLength, rule, label);
    }

    private static string Bounded(string value, int maxLength, string rule, string label) =>
        value.Length <= maxLength
            ? value
            : throw new DomainRuleException(rule, $"The {label} is at most {maxLength} characters long.");
}
