using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static Bootstrap.Analyzers.UseCaseTypes;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseValidatorAnalyzer : DiagnosticAnalyzer
{
    private const string Creates = Namespace + ".ValidationRules.Creates";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.ValidatorsCallTheFactory];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.Invocation);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod.ReducedFrom ?? invocation.TargetMethod;
        if (method.ContainingNamespace?.ToDisplayString().StartsWith("FluentValidation", System.StringComparison.Ordinal) != true
            || RequestValidated(context.ContainingSymbol) is not { } request
            || DomainTypes.IsTestCode(context.Options, invocation.Syntax.SyntaxTree))
        {
            return;
        }
        if (method.Name == "RuleFor" && ChainedOn(invocation) is { } next && NameOf(next.TargetMethod) == Creates)
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.ValidatorsCallTheFactory, invocation.Syntax.GetLocation(), request.Name, method.Name));
    }

    private static ITypeSymbol? RequestValidated(ISymbol? member)
    {
        for (var type = member as INamedTypeSymbol ?? member?.ContainingType; type is not null; type = type.ContainingType)
        {
            for (var validator = type.BaseType; validator is not null; validator = validator.BaseType)
            {
                if (validator.OriginalDefinition.ToDisplayString() == Validator && validator.TypeArguments[0] is var request
                    && (Implemented(request, Command) is not null || Implemented(request, Query) is not null))
                {
                    return request;
                }
            }
        }
        return null;
    }

    private static IInvocationOperation? ChainedOn(IOperation current)
    {
        var parent = current.Parent;
        while (parent is IConversionOperation)
            parent = parent.Parent;
        return parent is IArgumentOperation { Parent: IInvocationOperation next, Parameter.Ordinal: 0 } && next.TargetMethod.IsExtensionMethod ? next : null;
    }

    private static string NameOf(IMethodSymbol method) => $"{(method.ReducedFrom ?? method).ContainingType.ToDisplayString()}.{method.Name}";
}
