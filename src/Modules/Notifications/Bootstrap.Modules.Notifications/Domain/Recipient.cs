using System.Net.Mail;

namespace Bootstrap.Modules.Notifications.Domain;

/// <summary>
/// Who an item's assignee is by mail. An assignee is free text in Todos: an address is used as it is,
/// and a user name gets the configured domain (<c>ana</c> becomes <c>ana@bootstrap.test</c>).
/// </summary>
internal static class Recipient
{
    public static string? FromAssignee(string? assignee, string domain)
    {
        var trimmed = assignee?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;

        var address = trimmed.Contains('@', StringComparison.Ordinal) ? trimmed : $"{trimmed}@{domain}";
        return address.Length <= Notification.RecipientMaxLength && MailAddress.TryCreate(address, out var parsed) && parsed.Address == address
            ? address
            : null;
    }
}
