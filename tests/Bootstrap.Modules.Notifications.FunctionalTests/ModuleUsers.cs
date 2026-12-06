using Microsoft.Data.SqlClient;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

/// <summary>
/// The connection strings of the modules' own logins, as the server reads them (<c>ConnectionStrings:bootstrap-{schema}</c>).
/// The logins are named after the test database, so the functional test projects, which share one SQL Server, never share one.
/// </summary>
public sealed class ModuleUsers(string deploy)
{
    public static readonly string[] Schemas = ["todos", "notifications", "flags"];

    private readonly string _password = $"Aa1!{Guid.NewGuid():N}";

    public string For(string schema) => new SqlConnectionStringBuilder(deploy)
    {
        UserID = $"{new SqlConnectionStringBuilder(deploy).InitialCatalog}_{schema}",
        Password = _password,
    }.ConnectionString;
}
