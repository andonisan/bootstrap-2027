using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

internal static class LabelValueFlow
{
    public const string RuleCode = "Bootstrap.BuildingBlocks.Results.RuleCode";

    private const int Depth = 4;

    public static bool FromTheCode(IOperation value) => FromTheCode(value, Depth);

    private static bool FromTheCode(IOperation value, int depth)
    {
        value = TelemetryValuesAnalyzer.Unwrapped(value);
        if (value.ConstantValue.HasValue || value.Type?.TypeKind == TypeKind.Enum || IsRuleCodeText(value))
            return true;
        if (depth == 0)
            return false;
        return value switch
        {
            IFieldReferenceOperation { Field: { IsStatic: true, IsReadOnly: true } } => true,
            IConditionalOperation { WhenFalse: { } otherwise } conditional => FromTheCode(conditional.WhenTrue, depth - 1) && FromTheCode(otherwise, depth - 1),
            ICoalesceOperation coalesce => FromTheCode(coalesce.Value, depth - 1) && FromTheCode(coalesce.WhenNull, depth - 1),
            ISwitchExpressionOperation choice => choice.Arms.All(arm => TelemetryValuesAnalyzer.Unwrapped(arm.Value) is IThrowOperation || FromTheCode(arm.Value, depth - 1)),
            ILocalReferenceOperation local => LocalFromTheCode(local, depth - 1),
            IInvocationOperation call => ReturnsFromTheCode(call, depth - 1),
            _ => false,
        };
    }

    private static bool IsRuleCodeText(IOperation value) =>
        value is IPropertyReferenceOperation { Property.Name: "Text" } text && text.Property.ContainingType.ToDisplayString() == RuleCode;

    private static IOperation Root(IOperation operation)
    {
        while (operation.Parent is not null)
            operation = operation.Parent;
        return operation;
    }

    private static bool LocalFromTheCode(ILocalReferenceOperation reference, int depth)
    {
        var writes = new List<IOperation>();
        var declared = false;
        foreach (var operation in Root(reference).Descendants())
        {
            if (operation is IVariableDeclaratorOperation declarator && SymbolEqualityComparer.Default.Equals(declarator.Symbol, reference.Local))
            {
                declared = true;
                if (declarator.Initializer is { } initializer)
                    writes.Add(initializer.Value);
            }
            else if (operation is ILocalReferenceOperation other && SymbolEqualityComparer.Default.Equals(other.Local, reference.Local)
                && !WriteOf(other, writes))
            {
                return false;
            }
        }
        return declared && writes.Count > 0 && writes.All(write => FromTheCode(write, depth));
    }

    private static bool WriteOf(ILocalReferenceOperation reference, List<IOperation> writes)
    {
        switch (reference.Parent)
        {
            case ISimpleAssignmentOperation assignment when assignment.Target == reference:
                writes.Add(assignment.Value);
                return true;
            case ICompoundAssignmentOperation or IIncrementOrDecrementOperation or IDeconstructionAssignmentOperation or ITupleOperation:
                return false;
            case IArgumentOperation argument:
                return argument.Parameter?.RefKind is null or RefKind.None or RefKind.In;
            default:
                return true;
        }
    }

    private static bool ReturnsFromTheCode(IInvocationOperation call, int depth)
    {
        var method = call.TargetMethod;
        if (!Readable(method) || call.Instance is not (null or IInstanceReferenceOperation) || call.SemanticModel is not { } model)
            return false;
        var declaration = method.DeclaringSyntaxReferences[0];
        var caller = model.GetEnclosingSymbol(call.Syntax.SpanStart)?.ContainingType;
        if (declaration.SyntaxTree != call.Syntax.SyntaxTree || !SymbolEqualityComparer.Default.Equals(method.ContainingType, caller))
            return false;
        var returned = Returns(model.GetOperation(declaration.GetSyntax())).ToArray();
        return returned.Length > 0 && returned.All(value => value is not null && FromTheCode(value, depth));
    }

    private static IEnumerable<IOperation?> Returns(IOperation? body) => body is null
        ? []
        : body.Descendants().OfType<IReturnOperation>().Where(ret => !InsideAFunction(ret, body)).Select(ret => ret.ReturnedValue);

    private static bool InsideAFunction(IOperation operation, IOperation body)
    {
        for (var parent = operation.Parent; parent is not null && parent != body; parent = parent.Parent)
        {
            if (parent is IAnonymousFunctionOperation or ILocalFunctionOperation)
                return true;
        }
        return false;
    }

    private static bool Readable(IMethodSymbol method) => !Overridable(method) && !method.IsExtern && method.DeclaringSyntaxReferences.Length == 1;

    private static bool Overridable(IMethodSymbol method) => method.IsAbstract || method.IsVirtual || method.IsOverride;
}
