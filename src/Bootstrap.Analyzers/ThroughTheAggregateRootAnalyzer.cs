using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

/// <summary>
/// DDD002. A child entity derives Entity and not AggregateRoot. Its mutators are not public, and only code in its own
/// namespace (the aggregate root's) calls a non-public method of it. A public method of a child entity that returns
/// nothing can only change it, so it is reported where it is declared.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ThroughTheAggregateRootAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.ThroughTheAggregateRoot];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeCall, OperationKind.Invocation, OperationKind.MethodReference);
        context.RegisterSymbolAction(AnalyzeDeclaration, SymbolKind.Method);
    }

    private static bool IsChild(INamedTypeSymbol? type) =>
        type is not null && DomainTypes.DerivesFrom(type, DomainTypes.Entity)
        && type.ToDisplayString() != DomainTypes.AggregateRoot && !DomainTypes.DerivesFrom(type, DomainTypes.AggregateRoot);

    private static void AnalyzeCall(OperationAnalysisContext context)
    {
        var method = context.Operation switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IMethodReferenceOperation reference => reference.Method,
            _ => null,
        };
        if (method?.ContainingType is not { } child || !IsChild(child) || method.DeclaredAccessibility == Accessibility.Public)
            return;
        var caller = context.ContainingSymbol.ContainingType;
        if (SymbolEqualityComparer.Default.Equals(caller?.ContainingNamespace, child.ContainingNamespace)
            || DomainTypes.IsTestCode(context.Options, context.Operation.Syntax.SyntaxTree))
        {
            return;
        }
        context.ReportDiagnostic(Diagnostic.Create(Rules.ThroughTheAggregateRoot, context.Operation.Syntax.GetLocation(),
            $"'{child.Name}.{method.Name}' changes a child entity from outside its aggregate; call a method of the aggregate root instead"));
    }

    private static bool IsPublicCommand(IMethodSymbol method) =>
        method is { MethodKind: MethodKind.Ordinary, IsStatic: false, ReturnsVoid: true, DeclaredAccessibility: Accessibility.Public };

    private static void AnalyzeDeclaration(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!IsPublicCommand(method) || !IsChild(method.ContainingType))
            return;
        var location = method.Locations.FirstOrDefault();
        if (location is null)
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.ThroughTheAggregateRoot, location,
            $"'{method.ContainingType.Name}.{method.Name}' is a public mutator of a child entity; make it internal and call it from the aggregate root"));
    }
}
