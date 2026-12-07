using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using static Bootstrap.Analyzers.UseCaseTypes;

namespace Bootstrap.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseCodeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        Rules.EndpointInjectsItsHandler, Rules.RoutesOnlyInUseCases, Rules.QueriesDoNotWrite, Rules.HandlersLeaveTelemetryToTheDecorator,
        Rules.HandlersReturnExpectedFailures, Rules.EndpointsDeclareAPermission, Rules.CreatingEndpointsTakeAnIdempotencyKey,
    ];

    private const string RequirePermission = "Bootstrap.BuildingBlocks.Authorization.AuthorizationExtensions.RequirePermission";
    private const string AllowAnonymous = "Microsoft.AspNetCore.Builder.AuthorizationEndpointConventionBuilderExtensions.AllowAnonymous";
    private const string WithIdempotencyKey = "Bootstrap.BuildingBlocks.Http.IdempotencyExtensions.WithIdempotencyKey";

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

        var delegates = invocation.Arguments.Where(a => a.Parameter?.Type.ToDisplayString() == "System.Delegate").ToArray();
        if (delegates.Length > 0)
            AnalyzeConventions(context, invocation, useCase, delegates);

        foreach (var argument in delegates)
        {
            foreach (var parameter in ParametersOf(argument.Value).Where(parameter => !Allowed(parameter.Type, useCase)))
                context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointInjectsItsHandler, parameter.Locations.FirstOrDefault() ?? argument.Syntax.GetLocation(),
                    useCase.Name, parameter.Type.ToDisplayString()));
            var handlers = ParametersOf(argument.Value).Count(parameter => IsHandlerContract(parameter.Type));
            if (handlers > 1)
                context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointInjectsItsHandler, argument.Syntax.GetLocation(), useCase.Name, handlers.ToString(CultureInfo.InvariantCulture) + " handlers"));
        }
    }

    private static void AnalyzeConventions(OperationAnalysisContext context, IInvocationOperation map, INamedTypeSymbol useCase, IArgumentOperation[] delegates)
    {
        var conventions = Conventions(map);
        if (!conventions.Contains(RequirePermission) && !conventions.Contains(AllowAnonymous))
            context.ReportDiagnostic(Diagnostic.Create(Rules.EndpointsDeclareAPermission, map.Syntax.GetLocation(), useCase.Name));
        if (!conventions.Contains(WithIdempotencyKey) && delegates.Any(argument => Creates(argument.Value)))
            context.ReportDiagnostic(Diagnostic.Create(Rules.CreatingEndpointsTakeAnIdempotencyKey, map.Syntax.GetLocation(), useCase.Name));
    }

    private static HashSet<string> Conventions(IInvocationOperation map)
    {
        var names = new HashSet<string>(System.StringComparer.Ordinal);
        for (var next = ChainedOn(map); next is not null; next = ChainedOn(next))
            names.Add(NameOf(next.TargetMethod));

        for (var receiver = ReceiverOf(map); receiver is IInvocationOperation call; receiver = ReceiverOf(call))
            names.Add(NameOf(call.TargetMethod));
        return names;
    }

    private static IInvocationOperation? ChainedOn(IOperation current)
    {
        var child = current;
        var parent = current.Parent;
        while (parent is IConversionOperation)
        {
            child = parent;
            parent = parent.Parent;
        }
        return parent switch
        {
            IArgumentOperation { Parent: IInvocationOperation next } argument when IsReceiver(argument) => next,
            IInvocationOperation next when ReferenceEquals(next.Instance, child) => next,
            _ => null,
        };
    }

    private static bool IsReceiver(IArgumentOperation argument) =>
        argument.Parameter is { Ordinal: 0, ContainingSymbol: IMethodSymbol { IsExtensionMethod: true } };

    private static IOperation? ReceiverOf(IInvocationOperation invocation)
    {
        var receiver = invocation.Instance ?? (invocation.TargetMethod.IsExtensionMethod
            ? invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value
            : null);
        while (receiver is IConversionOperation conversion)
            receiver = conversion.Operand;
        return receiver;
    }

    private static string NameOf(IMethodSymbol method) => $"{(method.ReducedFrom ?? method).ContainingType.ToDisplayString()}.{method.Name}";

    private static bool Creates(IOperation value) =>
        value.Descendants().OfType<IInvocationOperation>().Any(call =>
            call.TargetMethod.Name.StartsWith("Created", System.StringComparison.Ordinal)
            && call.TargetMethod.ContainingType.ToDisplayString() is "Microsoft.AspNetCore.Http.TypedResults" or "Microsoft.AspNetCore.Http.Results");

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
