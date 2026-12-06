using System.Net.Mail;
using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Notifications.Domain;

/// <summary>
/// Who an item's assignee is by mail. An assignee is free text in Todos: an address is used as it is,
/// and a user name gets the configured domain (<c>ana</c> becomes <c>ana@bootstrap.test</c>).
/// </summary>
internal readonly record struct Recipient : IValueObject<Recipient, string>
{
    public const int MaxLength = 254;

    private Recipient(string value) => Value = value;

    public string Value { get; }

    /// <summary>The address to mail, or null for nobody, or for text that is not an address that fits the column.</summary>
    public static Recipient? FromAssignee(string? assignee, string domain)
    {
        var trimmed = assignee?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;

        var address = trimmed.Contains('@', StringComparison.Ordinal) ? trimmed : $"{trimmed}@{domain}";
        return address.Length <= MaxLength && MailAddress.TryCreate(address, out var parsed) && parsed.Address == address
            ? new Recipient(address)
            : null;
    }

    static Recipient IValueObject<Recipient, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}
