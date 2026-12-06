using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

/// <summary>
/// CQS010: a switch over Result&lt;T&gt; has no discard, <c>var</c> or <c>default</c> arm.
/// CQS011: the handler of a minimal-API endpoint does not return Result&lt;T&gt;, or a Task or ValueTask of it.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ResultAnalyzer : DiagnosticAnalyzer
{
    private const string EndpointExtensions = "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.NoDiscardOnResult, Rules.EndpointsTranslateResults];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeSwitchExpression, SyntaxKind.SwitchExpression);
        context.RegisterSyntaxNodeAction(AnalyzeSwitchStatement, SyntaxKind.SwitchStatement);
        context.RegisterOperationAction(AnalyzeMap, OperationKind.Invocation);
    }

    private static bool IsCatchAll(PatternSyntax pattern) => pattern is DiscardPatternSyntax or VarPatternSyntax;

    private static void AnalyzeSwitchExpression(SyntaxNodeAnalysisContext context)
    {
        var node = (SwitchExpressionSyntax)context.Node;
        var type = context.SemanticModel.GetTypeInfo(node.GoverningExpression, context.CancellationToken).Type;
        if (type is null || !DomainTypes.IsResult(type))
            return;
        foreach (var arm in node.Arms.Where(arm => IsCatchAll(arm.Pattern)))
            context.ReportDiagnostic(Diagnostic.Create(Rules.NoDiscardOnResult, arm.GetLocation(), type.ToDisplayString()));
    }

    private static void AnalyzeSwitchStatement(SyntaxNodeAnalysisContext context)
    {
        var node = (SwitchStatementSyntax)context.Node;
        var type = context.SemanticModel.GetTypeInfo(node.Expression, context.CancellationToken).Type;
        if (type is null || !DomainTypes.IsResult(type))
            return;
        var catchAll = node.Sections.SelectMany(section => section.Labels)
            .Where(label => label is DefaultSwitchLabelSyntax || (label is CasePatternSwitchLabelSyntax pattern && IsCatchAll(pattern.Pattern)));
        foreach (var label in catchAll)
            context.ReportDiagnostic(Diagnostic.Create(Rules.NoDiscardOnResult, label.GetLocation(), type.ToDisplayString()));
    }

    private static void AnalyzeMap(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!method.Name.StartsWith("Map", System.StringComparison.Ordinal) || method.ContainingType?.ToDisplayString() != EndpointExtensions)
            return;
        foreach (var argument in invocation.Arguments.Where(a => a.Parameter?.Type.ToDisplayString() == "System.Delegate"))
        {
            var returned = Unwrap(ReturnTypeOf(argument.Value));
            if (returned is not null && DomainTypes.IsResult(returned))
                context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointsTranslateResults, argument.Value.Syntax.GetLocation(), returned.ToDisplayString()));
        }
    }

    private static ITypeSymbol? ReturnTypeOf(IOperation value)
    {
        while (value is IConversionOperation conversion)
            value = conversion.Operand;
        return value is IDelegateCreationOperation creation
            ? creation.Target switch
            {
                IAnonymousFunctionOperation lambda => lambda.Symbol.ReturnType,
                IMethodReferenceOperation reference => reference.Method.ReturnType,
                _ => null,
            }
            : null;
    }

    /// <summary>T from Task&lt;T&gt; or ValueTask&lt;T&gt;; any other type as it is.</summary>
    private static ITypeSymbol? Unwrap(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsGenericType: true, TypeArguments.Length: 1 } named
        && named.ContainingNamespace?.ToDisplayString() == "System.Threading.Tasks"
        && named.Name is "Task" or "ValueTask"
            ? named.TypeArguments[0]
            : type;
}
