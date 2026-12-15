using System.Text.Json;
using ArchUnitNET.Loader;
using Assembly = System.Reflection.Assembly;

namespace Bootstrap.ArchitectureTests;

public sealed class IntendedArchitectureTests
{
    private const string ModuleClass = "the module class";

    private static readonly string ArchitectureFile = Path.Combine(AppContext.BaseDirectory, "architecture.json");

    [Fact]
    public void The_projects_depend_on_each_other_as_architecture_json_says()
    {
        var (parts, dependencies) = ProjectDependencies();

        Agrees(IntendedArchitecture.Contradictions("projects", IntendedArchitecture.Read(ArchitectureFile, "projects"), parts, dependencies));
    }

    [Fact]
    public void The_layers_of_every_module_use_each_other_as_architecture_json_says()
    {
        var (parts, dependencies) = LayerDependencies();

        Agrees(IntendedArchitecture.Contradictions("layers", IntendedArchitecture.Read(ArchitectureFile, "layers"), parts, dependencies));
    }

    [Fact]
    public void A_dependency_the_file_does_not_allow_is_a_contradiction()
    {
        var found = IntendedArchitecture.Contradictions("layers", Intended(("Domain", []), ("Persistence", ["Domain"])), ["Domain", "Persistence"],
            [new Dependency("Persistence", "Domain", "Item uses ItemId"), new Dependency("Domain", "Persistence", "Item uses TodosDbContext")]);

        Assert.Equal(["Domain depends on Persistence (Item uses TodosDbContext), which the layers of architecture.json do not allow"], found);
    }

    [Fact]
    public void A_part_the_file_does_not_name_is_a_contradiction()
    {
        var found = IntendedArchitecture.Contradictions("layers", Intended(("Domain", [])), ["Domain", "Reports"], []);

        Assert.Equal(["Reports is not in the layers of architecture.json"], found);
    }

    [Fact]
    public void A_part_the_code_does_not_have_is_a_contradiction()
    {
        var found = IntendedArchitecture.Contradictions("projects", Intended(("Bootstrap.Server", []), ("Bootstrap.Legacy", [])), ["Bootstrap.Server"], []);

        Assert.Equal(["the projects of architecture.json name Bootstrap.Legacy, which the code does not have"], found);
    }

    [Fact]
    public void An_allowed_dependency_nothing_uses_is_a_contradiction()
    {
        var found = IntendedArchitecture.Contradictions("layers", Intended(("Domain", []), ("Features", ["Domain", "Persistence"]), ("Persistence", [])),
            ["Domain", "Features", "Persistence"], [new Dependency("Features", "Domain", "AddItem uses Item")]);

        Assert.Equal(["the layers of architecture.json let Features depend on Persistence, and nothing does: take it out"], found);
    }

    [Fact]
    public void Code_that_matches_the_file_has_no_contradiction()
    {
        var found = IntendedArchitecture.Contradictions("layers", Intended(("Domain", []), ("Persistence", ["Domain"])), ["Domain", "Persistence"],
            [new Dependency("Persistence", "Domain", "ItemConfiguration uses Item")]);

        Assert.Empty(found);
    }

    private static void Agrees(IReadOnlyList<string> contradictions) =>
        Assert.True(contradictions.Count == 0, string.Join(Environment.NewLine, contradictions));

    private static Dictionary<string, string[]> Intended(params (string Part, string[] MayUse)[] parts) =>
        parts.ToDictionary(part => part.Part, part => part.MayUse, StringComparer.Ordinal);

    private static (string[] Parts, Dependency[] Dependencies) ProjectDependencies()
    {
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        var dependencies = new List<Dependency>();
        var pending = new Queue<Assembly>([Assembly.Load("Bootstrap.Server")]);
        while (pending.TryDequeue(out var assembly))
        {
            var name = assembly.GetName().Name!;
            if (seen.Add(name))
            {
                foreach (var reference in assembly.GetReferencedAssemblies().Where(reference => reference.Name!.StartsWith("Bootstrap.", StringComparison.Ordinal)))
                {
                    dependencies.Add(new Dependency(name, reference.Name!, $"{name}.dll references {reference.Name}.dll"));
                    pending.Enqueue(Assembly.Load(reference));
                }
            }
        }
        return ([.. seen], [.. dependencies]);
    }

    private static (string[] Parts, Dependency[] Dependencies) LayerDependencies()
    {
        var architecture = new ArchLoader().LoadAssemblies([.. Modules.Assemblies]).Build();
        var parts = new SortedSet<string>(StringComparer.Ordinal);
        var dependencies = new List<Dependency>();
        foreach (var module in Modules.Assemblies.Select(Modules.NameOf))
        {
            foreach (var type in architecture.Types.Where(type => type.Assembly.FullName.StartsWith(module + ",", StringComparison.Ordinal)))
            {
                if (LayerOf(module, type.Namespace.FullName) is { } from)
                {
                    parts.Add(from);
                    dependencies.AddRange(type.Dependencies
                        .Where(dependency => dependency.Target.Assembly.FullName.StartsWith(module + ",", StringComparison.Ordinal))
                        .Select(dependency => (target: dependency.Target, to: TargetLayerOf(module, dependency.Target.Namespace.FullName)))
                        .Where(pair => pair.to is not null && pair.to != from)
                        .Select(pair => new Dependency(from, pair.to!, $"{type.FullName} uses {pair.target.FullName}")));
                }
            }
        }
        return ([.. parts], [.. dependencies]);
    }

    private static string? LayerOf(string module, string ns) =>
        ns.StartsWith(module + ".", StringComparison.Ordinal) ? ns[(module.Length + 1)..].Split('.')[0] : null;

    private static string? TargetLayerOf(string module, string ns) => ns == module ? ModuleClass : LayerOf(module, ns);
}

public sealed record Dependency(string From, string To, string Evidence);

public static class IntendedArchitecture
{
    public static IReadOnlyDictionary<string, string[]> Read(string path, string section)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty(section).EnumerateObject()
            .ToDictionary(part => part.Name, part => part.Value.EnumerateArray().Select(used => used.GetString()!).ToArray(), StringComparer.Ordinal);
    }

    public static IReadOnlyList<string> Contradictions(
        string section, IReadOnlyDictionary<string, string[]> intended, IReadOnlyCollection<string> parts, IReadOnlyCollection<Dependency> dependencies)
    {
        var found = new List<string>();
        found.AddRange(parts.Where(part => !intended.ContainsKey(part)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(part => $"{part} is not in the {section} of architecture.json"));
        found.AddRange(intended.Keys.Where(part => !parts.Contains(part, StringComparer.Ordinal)).Order(StringComparer.Ordinal)
            .Select(part => $"the {section} of architecture.json name {part}, which the code does not have"));
        found.AddRange(dependencies
            .Where(dependency => intended.TryGetValue(dependency.From, out var allowed) && !allowed.Contains(dependency.To, StringComparer.Ordinal))
            .GroupBy(dependency => $"{dependency.From} depends on {dependency.To}", StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key} ({group.First().Evidence}), which the {section} of architecture.json do not allow"));
        found.AddRange(intended
            .Where(part => parts.Contains(part.Key, StringComparer.Ordinal))
            .SelectMany(part => part.Value.Select(to => (From: part.Key, To: to)))
            .Where(edge => !dependencies.Any(dependency => dependency.From == edge.From && dependency.To == edge.To))
            .Select(edge => $"the {section} of architecture.json let {edge.From} depend on {edge.To}, and nothing does: take it out")
            .Order(StringComparer.Ordinal));
        return found;
    }
}
