using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TelemetryValuesAnalyzer : DiagnosticAnalyzer
{
    private const string SpanTag = "Bootstrap.BuildingBlocks.UseCases.SpanTagAttribute";
    private const string TypedValueObject = "Bootstrap.BuildingBlocks.Domain.IValueObject<TSelf, TValue>";
    private const string KeyValuePair = "System.Collections.Generic.KeyValuePair<TKey, TValue>";
    private const string TagList = "System.Diagnostics.TagList";

    private static readonly HashSet<string> Instruments =
    [
        "System.Diagnostics.Metrics.Counter<T>.Add", "System.Diagnostics.Metrics.UpDownCounter<T>.Add",
        "System.Diagnostics.Metrics.Histogram<T>.Record", "System.Diagnostics.Metrics.Gauge<T>.Record",
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.SpanTagsAreIds, Rules.MetricLabelsFromTheCode];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeSpanTag, SymbolKind.Property);
        context.RegisterOperationAction(AnalyzeMeasurement, OperationKind.Invocation);
    }

    private static void AnalyzeSpanTag(SymbolAnalysisContext context)
    {
        var property = (IPropertySymbol)context.Symbol;
        if (!property.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == SpanTag) || IsId(property.Type))
            return;
        context.ReportDiagnostic(Diagnostic.Create(Rules.SpanTagsAreIds, property.Locations.FirstOrDefault(), property.Name, property.Type.ToDisplayString()));
    }

    private static bool IsId(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
            type = nullable.TypeArguments[0];
        if (type.TypeKind == TypeKind.Enum || type.ToDisplayString() == "System.Guid")
            return true;
        return (type.Name.EndsWith("Id", System.StringComparison.Ordinal) || type.Name.EndsWith("Key", System.StringComparison.Ordinal))
            && type.AllInterfaces.Any(contract => contract.OriginalDefinition.ToDisplayString() == TypedValueObject);
    }

    private static void AnalyzeMeasurement(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!Instruments.Contains($"{method.ContainingType.OriginalDefinition.ToDisplayString()}.{method.Name}"))
            return;
        foreach (var argument in invocation.Arguments.Where(argument => argument.Parameter?.Ordinal > 0))
        {
            var values = LabelValues(argument.Value).ToArray();
            if (values.Length == 0 && !IsEmpty(argument.Value))
                context.ReportDiagnostic(Diagnostic.Create(Rules.MetricLabelsFromTheCode, argument.Syntax.GetLocation(), argument.Syntax.ToString()));
            foreach (var value in values.Where(value => !FromTheCode(value)))
                context.ReportDiagnostic(Diagnostic.Create(Rules.MetricLabelsFromTheCode, value.Syntax.GetLocation(), value.Syntax.ToString()));
        }
    }

    private static IEnumerable<IOperation> LabelValues(IOperation tags) =>
        new[] { tags }.Concat(tags.Descendants()).SelectMany(operation => operation switch
        {
            IObjectCreationOperation creation when creation.Type?.OriginalDefinition.ToDisplayString() == KeyValuePair && creation.Arguments.Length == 2 =>
                [creation.Arguments[1].Value],
            IInvocationOperation { TargetMethod.Name: "Create" } call when call.TargetMethod.ContainingType.ToDisplayString() == "System.Collections.Generic.KeyValuePair" =>
                [call.Arguments[1].Value],
            IInvocationOperation { TargetMethod.Name: "Add", Arguments.Length: 2 } call when call.TargetMethod.ContainingType.ToDisplayString() == TagList =>
                [call.Arguments[1].Value],
            _ => Enumerable.Empty<IOperation>(),
        });

    private static bool IsEmpty(IOperation tags) => Unwrapped(tags) switch
    {
        IArrayCreationOperation array => array.Initializer is null || array.Initializer.ElementValues.Length == 0,
        ICollectionExpressionOperation collection => collection.Elements.Length == 0,
        _ => false,
    };

    private static bool FromTheCode(IOperation value)
    {
        value = Unwrapped(value);
        return value.ConstantValue.HasValue || value.Type?.TypeKind == TypeKind.Enum;
    }

    private static IOperation Unwrapped(IOperation value)
    {
        while (value is IConversionOperation conversion)
            value = conversion.Operand;
        return value;
    }
}
