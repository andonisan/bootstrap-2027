using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static Bootstrap.Analyzers.UseCaseTypes;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseSaveAnalyzer : DiagnosticAnalyzer
{
    private const string DbContext = "Microsoft.EntityFrameworkCore.DbContext";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.UseCasesSaveWithSaveAsync];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Invocation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (method.Name is not ("SaveChanges" or "SaveChangesAsync") || !IsDbContext(method.ContainingType))
            return;
        var type = context.ContainingSymbol as INamedTypeSymbol ?? context.ContainingSymbol.ContainingType;
        if (type is null || !UseCaseNamespace.IsMatch(type.ContainingNamespace?.ToDisplayString() ?? string.Empty))
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.UseCasesSaveWithSaveAsync, invocation.Syntax.GetLocation(), type.Name, method.Name));
    }

    private static bool IsDbContext(ITypeSymbol? type) => type?.ToDisplayString() == DbContext || DomainTypes.DerivesFrom(type, DbContext);
}
