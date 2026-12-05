using System.Reflection;

namespace Bootstrap.ArchitectureTests;

internal static class Modules
{
    public const string Prefix = "Bootstrap.Modules.";

    private static readonly Assembly Server = Assembly.Load("Bootstrap.Server");

    public static IReadOnlyList<Assembly> Assemblies { get; } = Server.GetReferencedAssemblies()
        .Where(reference => reference.Name!.StartsWith(Prefix, StringComparison.Ordinal) && !IsContracts(reference.Name))
        .Select(Assembly.Load)
        .ToArray();

    public static IReadOnlyList<Assembly> Contracts { get; } = Assemblies
        .SelectMany(module => module.GetReferencedAssemblies())
        .Where(reference => IsContracts(reference.Name!))
        .DistinctBy(reference => reference.Name, StringComparer.Ordinal)
        .Select(Assembly.Load)
        .ToArray();

    public static bool IsContracts(string assemblyName) => assemblyName.EndsWith(".Contracts", StringComparison.Ordinal);

    public static string NameOf(Assembly module) => module.GetName().Name!;
}
