using System.Reflection;

namespace Bootstrap.ArchitectureTests;

internal static class Modules
{
    public const string Prefix = "Bootstrap.Modules.";

    private static readonly Assembly Server = Assembly.Load("Bootstrap.Server");

    public static IReadOnlyList<Assembly> Assemblies { get; } = Server.GetReferencedAssemblies()
        .Where(reference => reference.Name!.StartsWith(Prefix, StringComparison.Ordinal))
        .Select(Assembly.Load)
        .ToArray();

    public static string NameOf(Assembly module) => module.GetName().Name!;
}
