using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Bootstrap.Analyzers.Tests;

internal static class AnalyzerRunner
{
    private static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)),
        MetadataReference.CreateFromFile(typeof(ILogger).Assembly.Location),
    ];

    public static async Task<string[]> DiagnosticIdsAsync(DiagnosticAnalyzer analyzer, string source, bool compositionRoot = false)
    {
        var ct = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path: "Test.cs", cancellationToken: ct);
        var compilation = CSharpCompilation.Create("Test", [tree], References, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics(ct).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(e => e.ToString())));

        var options = new AnalyzerOptions([], new Options(compositionRoot));
        var diagnostics = await compilation.WithAnalyzers([analyzer], options).GetAnalyzerDiagnosticsAsync(ct);
        return [.. diagnostics.Select(d => d.Id)];
    }

    private sealed class Options(bool compositionRoot) : AnalyzerConfigOptionsProvider
    {
        private readonly TreeOptions _tree = new(compositionRoot);

        public override AnalyzerConfigOptions GlobalOptions => _tree;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _tree;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _tree;
    }

    private sealed class TreeOptions(bool compositionRoot) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            value = compositionRoot && key == "bootstrap_composition_root" ? "true" : null;
            return value is not null;
        }

        public override IEnumerable<string> Keys =>
            compositionRoot ? ImmutableArray.Create("bootstrap_composition_root") : ImmutableArray<string>.Empty;
    }
}
