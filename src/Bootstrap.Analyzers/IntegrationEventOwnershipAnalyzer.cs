using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

/// <summary>
/// BOOT003. An integration event is a type that implements Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent.
/// It is declared in an assembly named Bootstrap.Modules.&lt;Name&gt;.Contracts, and only that assembly and
/// Bootstrap.Modules.&lt;Name&gt; may create one: <c>new</c> (explicit or target-typed) and <c>with</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IntegrationEventOwnershipAnalyzer : DiagnosticAnalyzer
{
    private const string IntegrationEvent = "Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent";
    private static readonly Regex ContractsAssembly = new(@"^(Bootstrap\.Modules\.[A-Za-z0-9_]+)\.Contracts$", RegexOptions.CultureInvariant, System.TimeSpan.FromSeconds(1));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.IntegrationEventOwnership];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var marker = start.Compilation.GetTypeByMetadataName(IntegrationEvent);
            if (marker is null)
                return;
            var assembly = start.Compilation.AssemblyName ?? string.Empty;
            start.RegisterSymbolAction(symbol => AnalyzeDeclaration(symbol, marker, assembly), SymbolKind.NamedType);
            start.RegisterOperationAction(operation => AnalyzeCreation(operation, marker, assembly), OperationKind.ObjectCreation, OperationKind.With);
        });
    }

    private static void AnalyzeDeclaration(SymbolAnalysisContext context, INamedTypeSymbol marker, string assembly)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsAbstract || type.TypeKind == TypeKind.Interface || !Implements(type, marker) || ContractsAssembly.IsMatch(assembly))
            return;

        var location = type.Locations.FirstOrDefault();
        if (location?.SourceTree is null || IsTestCode(context.Options, location.SourceTree))
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.IntegrationEventOwnership, location,
            $"'{type.Name}' is an integration event outside a Bootstrap.Modules.<Name>.Contracts project; declare it in the Contracts project of the module that publishes it"));
    }

    private static void AnalyzeCreation(OperationAnalysisContext context, INamedTypeSymbol marker, string assembly)
    {
        if (context.Operation.Type is not INamedTypeSymbol type || !Implements(type, marker) || IsTestCode(context.Options, context.Operation.Syntax.SyntaxTree))
            return;

        var owner = ContractsAssembly.Match(type.ContainingAssembly?.Name ?? string.Empty);
        if (!owner.Success || assembly == owner.Groups[1].Value || assembly == owner.Value)
            return;

        var verb = context.Operation.Kind == OperationKind.With ? "copies" : "creates";
        context.ReportDiagnostic(Diagnostic.Create(Rules.IntegrationEventOwnership, context.Operation.Syntax.GetLocation(),
            $"This {verb} '{type.Name}', an integration event of {owner.Groups[1].Value}; only that module publishes it, and other modules receive it from the outbox"));
    }

    private static bool Implements(INamedTypeSymbol type, INamedTypeSymbol marker) =>
        type.AllInterfaces.Contains(marker, SymbolEqualityComparer.Default);

    private static bool IsTestCode(AnalyzerOptions options, SyntaxTree tree) =>
        options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(Rules.TestCodeOption, out var value)
        && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);
}
