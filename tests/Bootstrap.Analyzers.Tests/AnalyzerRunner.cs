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

    public static Task<string[]> DiagnosticIdsAsync(DiagnosticAnalyzer analyzer, string source, bool compositionRoot = false) =>
        DiagnosticIdsAsync(analyzer, source, "Test", [], compositionRoot ? ["bootstrap_composition_root"] : []);

    /// <summary>Compiles <paramref name="source"/> as the assembly <paramref name="assemblyName"/> and returns the analyzer's diagnostic ids.</summary>
    public static async Task<string[]> DiagnosticIdsAsync(
        DiagnosticAnalyzer analyzer, string source, string assemblyName, MetadataReference[] references, string[] trueOptions) =>
        [.. (await DiagnosticsAsync(analyzer, source, assemblyName, references, trueOptions)).Select(d => d.Id)];

    public static async Task<Diagnostic[]> DiagnosticsAsync(
        DiagnosticAnalyzer analyzer, string source, string assemblyName, MetadataReference[] references, string[] trueOptions)
    {
        var ct = TestContext.Current.CancellationToken;
        var compilation = Compile(source, assemblyName, references);
        var options = new AnalyzerOptions([], new Options(trueOptions));
        return [.. await compilation.WithAnalyzers([analyzer], options).GetAnalyzerDiagnosticsAsync(ct)];
    }

    /// <summary>Compiles a library that another test source can reference, failing the test on a compiler error.</summary>
    public static CSharpCompilation Compile(string source, string assemblyName, MetadataReference[] references)
    {
        var ct = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path: "Test.cs", cancellationToken: ct);
        var compilation = CSharpCompilation.Create(assemblyName, [tree], [.. References, .. references], new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var errors = compilation.GetDiagnostics(ct).Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(e => e.ToString())));
        return compilation;
    }

    private sealed class Options(string[] trueOptions) : AnalyzerConfigOptionsProvider
    {
        private readonly TreeOptions _tree = new(trueOptions);

        public override AnalyzerConfigOptions GlobalOptions => _tree;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _tree;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _tree;
    }

    private sealed class TreeOptions(string[] trueOptions) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value)
        {
            value = trueOptions.Contains(key, StringComparer.Ordinal) ? "true" : null;
            return value is not null;
        }

        public override IEnumerable<string> Keys => ImmutableArray.Create(trueOptions);
    }
}
