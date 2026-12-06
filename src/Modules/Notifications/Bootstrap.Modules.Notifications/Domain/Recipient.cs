using System.Net.Mail;
using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Notifications.Domain;

internal readonly record struct Recipient : IValueObject<Recipient, string>
{
    public const int MaxLength = 254;

    private Recipient(string value) => Value = value;

    public string Value { get; }

    public static Recipient? FromAssignee(string? assignee, string domain)
    {
        var trimmed = assignee?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;

        var address = trimmed.Contains('@', StringComparison.Ordinal) ? trimmed : $"{trimmed}@{domain}";
        return IsMailbox(address) ? new Recipient(address) : null;
    }

    private static bool IsMailbox(string address) =>
        address.Length <= MaxLength && MailAddress.TryCreate(address, out var parsed) && parsed.Address == address;

    static Recipient IValueObject<Recipient, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}
