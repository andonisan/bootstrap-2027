using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using static Bootstrap.Analyzers.UseCaseTypes;

namespace Bootstrap.Analyzers;

/// <summary>
/// CQS002, CQS003 and CQS009, the types of a use case: a command or a query has one handler (CQS002) and lives with it
/// inside its use case (CQS003), and a command has a validator, or says why not (CQS009). Test code is exempt.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UseCaseShapeAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.OneHandlerPerRequest, Rules.RequestInsideItsUseCase, Rules.CommandsHaveAValidator];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var seen = new Seen();
            start.RegisterSymbolAction(symbol => AnalyzeType(symbol, seen), SymbolKind.NamedType);
            start.RegisterCompilationEndAction(seen.Report);
        });
    }

    /// <summary>What the compilation declares, gathered type by type and reported once it is all known.</summary>
    private sealed class Seen
    {
        public ConcurrentBag<(INamedTypeSymbol Request, INamedTypeSymbol Handler)> Handlers { get; } = [];

        public ConcurrentBag<INamedTypeSymbol> Commands { get; } = [];

        public ConcurrentBag<ITypeSymbol> Validated { get; } = [];

        public void Report(CompilationAnalysisContext context)
        {
            foreach (var group in Handlers.GroupBy(pair => pair.Request, SymbolEqualityComparer.Default).Where(group => group.Skip(1).Any()))
            {
                var names = string.Join(", ", group.Select(pair => pair.Handler.ToDisplayString()).OrderBy(name => name, System.StringComparer.Ordinal));
                foreach (var (_, handler) in group)
                    context.ReportDiagnostic(Diagnostic.Create(Rules.OneHandlerPerRequest, handler.Locations.FirstOrDefault(), group.First().Request.Name, names));
            }
            var validated = new HashSet<ITypeSymbol>(Validated, SymbolEqualityComparer.Default);
            foreach (var command in Commands.Where(command => !validated.Contains(command)))
                context.ReportDiagnostic(Diagnostic.Create(Rules.CommandsHaveAValidator, command.Locations.FirstOrDefault(), command.Name));
        }
    }

    private static void AnalyzeType(SymbolAnalysisContext context, Seen seen)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind == TypeKind.Interface || IsTestCode(context.Options, type))
            return;

        if (ValidatedBy(type) is { } validated)
            seen.Validated.Add(validated);

        var request = Implemented(type, Command) ?? Implemented(type, Query);
        var handler = Implemented(type, CommandHandler) ?? Implemented(type, QueryHandler);
        if (request is null && handler is null)
            return;
        if (handler is not null && type.TypeKind == TypeKind.Class && !type.IsAbstract && !type.IsGenericType)
            seen.Handlers.Add(((INamedTypeSymbol)handler.TypeArguments[0], type));
        if (request is not null && Implemented(type, Command) is not null
            && !type.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == WithoutValidator))
        {
            seen.Commands.Add(type);
        }

        // A generic handler wraps another one: a decorator, not a use case.
        if (type.IsGenericType)
            return;
        if (!IsInsideAUseCase(type))
            context.ReportDiagnostic(Diagnostic.Create(Rules.RequestInsideItsUseCase, type.Locations.FirstOrDefault(), type.Name, KindOf(handler, request)));
    }

    private static ITypeSymbol? ValidatedBy(INamedTypeSymbol type)
    {
        for (var validator = type.BaseType; validator is not null; validator = validator.BaseType)
        {
            if (validator.OriginalDefinition.ToDisplayString() == Validator)
                return validator.TypeArguments[0];
        }
        return null;
    }

    private static bool IsInsideAUseCase(INamedTypeSymbol type) =>
        type.ContainingType is { } useCase && IsUseCase(useCase) && UseCaseNamespace.IsMatch(useCase.ContainingNamespace.ToDisplayString());

    private static string KindOf(INamedTypeSymbol? handler, INamedTypeSymbol? request) =>
        handler is not null ? "handler" : request?.Name == "ICommand" ? "command" : "query";
}
