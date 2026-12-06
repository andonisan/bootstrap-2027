using Npgsql;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

public sealed class ModuleUsers(string deploy)
{
    public static readonly string[] Schemas = ["todos", "notifications", "flags"];

    private readonly string _password = $"Aa1!{Guid.NewGuid():N}";

    public string For(string schema) => new NpgsqlConnectionStringBuilder(deploy)
    {
        Username = $"{new NpgsqlConnectionStringBuilder(deploy).Database}_{schema}",
        Password = _password,
    }.ConnectionString;
}
