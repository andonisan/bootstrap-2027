using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoSwallowedExceptionAnalyzer : DiagnosticAnalyzer
{
    private const string LoggerNamespace = "Microsoft.Extensions.Logging";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.NoSwallowedException];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(Analyze, SyntaxKind.CatchClause);
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var catchClause = (CatchClauseSyntax)context.Node;
        var statements = catchClause.Block.Statements;

        if (statements.Count == 1 && statements[0] is ReturnStatementSyntax { Expression: { } returned } && IsDefaultValue(returned, context.SemanticModel))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rules.NoSwallowedException, catchClause.CatchKeyword.GetLocation(),
                $"This catch only returns '{returned}'; let the exception propagate or handle it"));
            return;
        }

        var exceptionType = context.SemanticModel.Compilation.GetTypeByMetadataName("System.Exception");
        foreach (var call in catchClause.Block.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (IsLogCall(call, context.SemanticModel) && !PassesAnException(call, context.SemanticModel, exceptionType))
                context.ReportDiagnostic(Diagnostic.Create(Rules.NoSwallowedException, call.GetLocation(),
                    "This log call in a catch does not pass the exception; pass it so its type and stack trace are kept"));
        }
    }

    private static bool IsDefaultValue(ExpressionSyntax expression, SemanticModel model) => expression switch
    {
        LiteralExpressionSyntax literal => literal.IsKind(SyntaxKind.NullLiteralExpression)
            || literal.IsKind(SyntaxKind.FalseLiteralExpression)
            || literal.IsKind(SyntaxKind.DefaultLiteralExpression),
        DefaultExpressionSyntax => true,
        CollectionExpressionSyntax collection => collection.Elements.Count == 0,
        BaseObjectCreationExpressionSyntax creation => IsEmptyCreation(creation.ArgumentList, creation.Initializer)
            && IsCollection(model.GetTypeInfo(creation).Type),
        InvocationExpressionSyntax invocation => IsEmptyFactory(invocation, model),
        _ => false,
    };

    private static bool IsEmptyCreation(ArgumentListSyntax? arguments, InitializerExpressionSyntax? initializer) =>
        (arguments is null || arguments.Arguments.Count == 0) && (initializer is null || initializer.Expressions.Count == 0);

    private static bool IsCollection(ITypeSymbol? type) =>
        type is not null
        && type.SpecialType != SpecialType.System_String
        && type.AllInterfaces.Any(i => i.ToDisplayString() == "System.Collections.IEnumerable");

    private static bool IsEmptyFactory(InvocationExpressionSyntax invocation, SemanticModel model) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { Name: "Empty" } method
        && method.ContainingType.ToDisplayString() is "System.Array" or "System.Linq.Enumerable";

    private static bool IsLogCall(InvocationExpressionSyntax call, SemanticModel model) =>
        model.GetSymbolInfo(call).Symbol is IMethodSymbol method
        && method.Name.StartsWith("Log", System.StringComparison.Ordinal)
        && method.ContainingNamespace?.ToDisplayString() == LoggerNamespace;

    private static bool PassesAnException(InvocationExpressionSyntax call, SemanticModel model, INamedTypeSymbol? exceptionType) =>
        exceptionType is not null && call.ArgumentList.Arguments.Any(argument => DerivesFrom(model.GetTypeInfo(argument.Expression).Type, exceptionType));

    private static bool DerivesFrom(ITypeSymbol? type, INamedTypeSymbol baseType)
    {
        for (var current = type; current is not null; current = current.BaseType)
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
                return true;
        return false;
    }
}
