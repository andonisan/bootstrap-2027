using System.Data.Common;

namespace Bootstrap.Modules.Notifications.Email;

/// <summary>The SMTP server, from the <c>mailpit</c> connection string that Aspire sets: <c>Endpoint=smtp://host:port</c>.</summary>
internal sealed record SmtpEndpoint(string Host, int Port)
{
    public const string ConnectionName = "mailpit";

    public static SmtpEndpoint Parse(string connectionString)
    {
        var value = connectionString;
        if (connectionString.Contains('=', StringComparison.Ordinal))
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
            value = builder.TryGetValue("Endpoint", out var endpoint) ? endpoint as string : null;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == "smtp" && !uri.IsDefaultPort
            ? new SmtpEndpoint(uri.Host, uri.Port)
            : throw new FormatException($"ConnectionStrings:{ConnectionName} is not an smtp://host:port endpoint.");
    }
}
