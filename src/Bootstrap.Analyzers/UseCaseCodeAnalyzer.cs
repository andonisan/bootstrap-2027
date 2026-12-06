using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static Bootstrap.Analyzers.UseCaseTypes;

namespace Bootstrap.Analyzers;

/// <summary>
/// CQS004 to CQS008, the code of a use case: the endpoint injects its own handler only (CQS004), and only a use case maps
/// routes (CQS005); a query handler writes nothing (CQS006); a handler opens no span and records no metric (CQS007) and
/// throws nothing (CQS008). Test code is exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseCodeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        Rules.EndpointInjectsItsHandler, Rules.RoutesOnlyInUseCases, Rules.QueriesDoNotWrite, Rules.HandlersLeaveTelemetryToTheDecorator,
        Rules.HandlersReturnExpectedFailures,
    ];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeMap, OperationKind.Invocation);
        context.RegisterOperationAction(AnalyzeHandlerCode, OperationKind.Invocation, OperationKind.Throw, OperationKind.ObjectCreation,
            OperationKind.PropertyReference, OperationKind.FieldReference);
    }

    private static INamedTypeSymbol? EnclosingType(OperationAnalysisContext context) => context.ContainingSymbol switch
    {
        INamedTypeSymbol type => type,
        { } member => member.ContainingType,
        _ => null,
    };

    private static void AnalyzeMap(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        if (!method.Name.StartsWith("Map", System.StringComparison.Ordinal) || method.ContainingType?.ToDisplayString() != EndpointExtensions
            || DomainTypes.IsTestCode(context.Options, invocation.Syntax.SyntaxTree))
        {
            return;
        }

        var type = EnclosingType(context);
        var useCase = type;
        while (useCase is not null && !IsUseCase(useCase))
            useCase = useCase.ContainingType;
        if (useCase is null)
        {
            if (type?.ContainingNamespace.ToDisplayString().StartsWith("Bootstrap.Modules.", System.StringComparison.Ordinal) == true)
                context.ReportDiagnostic(Diagnostic.Create(Rules.RoutesOnlyInUseCases, invocation.Syntax.GetLocation(), type.Name));
            return;
        }

        foreach (var argument in invocation.Arguments.Where(a => a.Parameter?.Type.ToDisplayString() == "System.Delegate"))
        {
            foreach (var parameter in ParametersOf(argument.Value).Where(parameter => !Allowed(parameter.Type, useCase)))
                context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointInjectsItsHandler, parameter.Locations.FirstOrDefault() ?? argument.Syntax.GetLocation(),
                    useCase.Name, parameter.Type.ToDisplayString()));
            var handlers = ParametersOf(argument.Value).Count(parameter => IsHandlerContract(parameter.Type));
            if (handlers > 1)
                context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointInjectsItsHandler, argument.Syntax.GetLocation(), useCase.Name, handlers.ToString(CultureInfo.InvariantCulture) + " handlers"));
        }
    }

    private static ImmutableArray<IParameterSymbol> ParametersOf(IOperation value)
    {
        while (value is IConversionOperation conversion)
            value = conversion.Operand;
        return value is IDelegateCreationOperation creation
            ? creation.Target switch
            {
                IAnonymousFunctionOperation lambda => lambda.Symbol.Parameters,
                IMethodReferenceOperation reference => reference.Method.Parameters,
                _ => [],
            }
            : [];
    }

    private static bool IsHandlerContract(ITypeSymbol type) =>
        type is INamedTypeSymbol { IsGenericType: true } named && named.OriginalDefinition.ToDisplayString() is CommandHandler or QueryHandler;

    private static bool IsNestedIn(ITypeSymbol type, INamedTypeSymbol useCase)
    {
        for (var owner = type.ContainingType; owner is not null; owner = owner.ContainingType)
        {
            if (SymbolEqualityComparer.Default.Equals(owner, useCase))
                return true;
        }
        return false;
    }

    /// <summary>A value bound from the request, a type of the use case, the token, or the handler of the use case's own request.</summary>
    private static bool Allowed(ITypeSymbol type, INamedTypeSymbol useCase)
    {
        if (IsHandlerContract(type))
            return IsNestedIn(((INamedTypeSymbol)type).TypeArguments[0], useCase);
        if (type.ToDisplayString() is "System.Threading.CancellationToken" or "string" or "string?")
            return true;
        return type.IsValueType || IsNestedIn(type, useCase);
    }

    private static void AnalyzeHandlerCode(OperationAnalysisContext context)
    {
        var handler = EnclosingType(context);
        while (handler is not null && !IsHandler(handler))
            handler = handler.ContainingType;
        if (handler is null || handler.IsGenericType || DomainTypes.IsTestCode(context.Options, context.Operation.Syntax.SyntaxTree))
            return;

        switch (context.Operation)
        {
            case IThrowOperation:
                context.ReportDiagnostic(Diagnostic.Create(Rules.HandlersReturnExpectedFailures, context.Operation.Syntax.GetLocation(), handler.Name));
                break;
            case IInvocationOperation invocation:
                if (Implemented(handler, QueryHandler) is not null && Writes.Contains(invocation.TargetMethod.Name) && IsData(invocation.TargetMethod))
                    context.ReportDiagnostic(Diagnostic.Create(Rules.QueriesDoNotWrite, invocation.Syntax.GetLocation(), handler.Name, invocation.TargetMethod.Name));
                ReportInstrument(context, handler, invocation.TargetMethod.ContainingType);
                break;
            case IObjectCreationOperation creation:
                ReportInstrument(context, handler, creation.Type);
                break;
            case IMemberReferenceOperation reference:
                ReportInstrument(context, handler, reference.Member.ContainingType);
                ReportInstrument(context, handler, (reference.Member as IPropertySymbol)?.Type ?? (reference.Member as IFieldSymbol)?.Type);
                break;
        }
    }

    /// <summary>A method of EF Core or of the building blocks' persistence: what a query may not call to write.</summary>
    private static bool IsData(IMethodSymbol method)
    {
        var owner = (method.ReducedFrom ?? method).ContainingType;
        var space = owner?.ContainingNamespace.ToDisplayString() ?? string.Empty;
        return space.StartsWith("Microsoft.EntityFrameworkCore", System.StringComparison.Ordinal)
            || space == "Bootstrap.BuildingBlocks.Persistence"
            || DomainTypes.DerivesFrom(owner, "Microsoft.EntityFrameworkCore.DbContext");
    }

    private static void ReportInstrument(OperationAnalysisContext context, INamedTypeSymbol handler, ITypeSymbol? used)
    {
        if (used is null)
            return;
        var name = used.OriginalDefinition.ToDisplayString();
        if (Instruments.Contains(name) || used.Name.EndsWith("Telemetry", System.StringComparison.Ordinal))
            context.ReportDiagnostic(Diagnostic.Create(Rules.HandlersLeaveTelemetryToTheDecorator, context.Operation.Syntax.GetLocation(), handler.Name, used.Name));
    }
}
