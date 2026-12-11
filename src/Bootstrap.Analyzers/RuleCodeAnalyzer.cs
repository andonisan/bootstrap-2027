using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class RuleCodeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.RuleCodesAreConstants];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(Analyze, OperationKind.ObjectCreation, OperationKind.With);
    }

    private static void Analyze(OperationAnalysisContext context)
    {
        var operation = context.Operation;
        if (operation.Type?.ToDisplayString() != LabelValueFlow.RuleCode || DomainTypes.IsTestCode(context.Options, operation.Syntax.SyntaxTree))
            return;
        var where = Problem(operation);
        if (where is not null)
            context.ReportDiagnostic(Diagnostic.Create(Rules.RuleCodesAreConstants, operation.Syntax.GetLocation(), where));
    }

    private static string? Problem(IOperation operation)
    {
        if (operation is not IObjectCreationOperation creation)
            return "as a copy";
        if (!creation.Arguments.All(argument => argument.Value.ConstantValue.HasValue))
            return "from a value that is not a constant";
        var parent = operation.Parent;
        while (parent is IConversionOperation)
            parent = parent.Parent;
        return parent is IFieldInitializerOperation initializer && initializer.InitializedFields.All(field => field.IsStatic && field.IsReadOnly)
            ? null
            : "outside the initializer of a static readonly field";
    }
}
