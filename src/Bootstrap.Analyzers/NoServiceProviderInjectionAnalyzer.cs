using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoServiceProviderInjectionAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.NoServiceProviderInjection];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var serviceProvider = start.Compilation.GetTypeByMetadataName("System.IServiceProvider");
            if (serviceProvider is null)
                return;
            start.RegisterSymbolAction(symbol => Analyze(symbol, serviceProvider), SymbolKind.Method);
        });
    }

    private static void Analyze(SymbolAnalysisContext context, INamedTypeSymbol serviceProvider)
    {
        var constructor = (IMethodSymbol)context.Symbol;
        if (constructor.MethodKind != MethodKind.Constructor || constructor.IsImplicitlyDeclared)
            return;

        foreach (var parameter in constructor.Parameters.Where(p => IsServiceProvider(p.Type, serviceProvider)))
        {
            var location = parameter.Locations.FirstOrDefault();
            if (location?.SourceTree is null || IsCompositionRoot(context, location.SourceTree))
                continue;
            context.ReportDiagnostic(Diagnostic.Create(Rules.NoServiceProviderInjection, location, constructor.ContainingType.Name));
        }
    }

    private static bool IsServiceProvider(ITypeSymbol type, INamedTypeSymbol serviceProvider) =>
        SymbolEqualityComparer.Default.Equals(type, serviceProvider)
        || (type.TypeKind == TypeKind.Interface && type.AllInterfaces.Contains(serviceProvider, SymbolEqualityComparer.Default));

    private static bool IsCompositionRoot(SymbolAnalysisContext context, SyntaxTree tree) =>
        context.Options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(Rules.CompositionRootOption, out var value)
        && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);
}
