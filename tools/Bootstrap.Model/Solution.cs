using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace Bootstrap.Model;

internal static class Solution
{
    private const string SlowBuildHostExit = "The BuildHost process is not responding.";

    public static async Task<IReadOnlyList<Compilation>> LoadAsync(Repository repository, CancellationToken cancellationToken)
    {
        using var workspace = MSBuildWorkspace.Create(new Dictionary<string, string>(StringComparer.Ordinal) { ["Configuration"] = "Release" });
        _ = await workspace.OpenProjectAsync(repository.ServerProject, cancellationToken: cancellationToken);
        await workspace.OpenProjectAsync(repository.AppHostProject, cancellationToken: cancellationToken);
        var solution = workspace.CurrentSolution;
        var failures = workspace.Diagnostics
            .Where(diagnostic => diagnostic.Kind == WorkspaceDiagnosticKind.Failure)
            .Where(diagnostic => !(diagnostic.Message.Contains(SlowBuildHostExit, StringComparison.Ordinal) && EveryReferenceLoaded(solution)))
            .Select(diagnostic => diagnostic.Message)
            .ToArray();
        if (failures.Length > 0)
            throw new ExtractionException($"MSBuild could not load the projects:\n{string.Join('\n', failures)}");

        foreach (var id in solution.ProjectIds)
        {
            if (solution.GetProject(id)?.ParseOptions is { } options)
                solution = solution.WithProjectParseOptions(id, options.WithDocumentationMode(DocumentationMode.Parse));
        }

        var compilations = new List<Compilation>();
        foreach (var each in solution.Projects.Where(p => p.Name.StartsWith("Bootstrap.", StringComparison.Ordinal)).OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            var compilation = await each.GetCompilationAsync(cancellationToken)
                ?? throw new ExtractionException($"{each.Name} has no compilation");
            var errors = compilation.GetDiagnostics(cancellationToken).Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
            if (errors.Length > 0)
                throw new ExtractionException($"{each.Name} does not compile:\n{string.Join('\n', errors.Take(20))}");
            compilations.Add(compilation);
        }
        return compilations;
    }

    private static bool EveryReferenceLoaded(Microsoft.CodeAnalysis.Solution solution) =>
        solution.Projects.Any() && solution.Projects.All(project =>
            project.DocumentIds.Count > 0 && project.AllProjectReferences.All(reference => solution.ContainsProject(reference.ProjectId)));
}
