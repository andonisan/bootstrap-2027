using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Bootstrap.Analyzers;

/// <summary>What the CQS rules recognise: the use case contracts of the building blocks, by their full names.</summary>
internal static class UseCaseTypes
{
    public const string Namespace = "Bootstrap.BuildingBlocks.UseCases";
    public const string UseCase = Namespace + ".IUseCase";
    public const string Command = Namespace + ".ICommand<TValue>";
    public const string Query = Namespace + ".IQuery<TValue>";
    public const string CommandHandler = Namespace + ".ICommandHandler<TCommand, TValue>";
    public const string QueryHandler = Namespace + ".IQueryHandler<TQuery, TValue>";
    public const string WithoutValidator = Namespace + ".WithoutValidatorAttribute";
    public const string Validator = "FluentValidation.AbstractValidator<T>";
    public const string EndpointExtensions = "Microsoft.AspNetCore.Builder.EndpointRouteBuilderExtensions";

    public static readonly Regex UseCaseNamespace = new(@"^Bootstrap\.Modules\.[A-Za-z0-9_]+\.Features\.[A-Za-z0-9_]+\.UseCases$", RegexOptions.CultureInvariant, System.TimeSpan.FromSeconds(1));

    public static readonly HashSet<string> Writes =
    [
        "SaveChanges", "SaveChangesAsync", "SaveAsync", "Add", "AddAsync", "AddRange", "AddRangeAsync", "Attach", "AttachRange",
        "Update", "UpdateRange", "Remove", "RemoveRange", "ExecuteUpdate", "ExecuteUpdateAsync", "ExecuteDelete", "ExecuteDeleteAsync",
    ];

    public static readonly HashSet<string> Instruments =
    [
        "System.Diagnostics.Activity", "System.Diagnostics.ActivitySource", "System.Diagnostics.Metrics.Meter", "System.Diagnostics.Metrics.IMeterFactory",
        "System.Diagnostics.Metrics.Counter<T>", "System.Diagnostics.Metrics.Histogram<T>", "System.Diagnostics.Metrics.UpDownCounter<T>", "System.Diagnostics.Metrics.Gauge<T>",
    ];

    public static bool IsTestCode(AnalyzerOptions options, ISymbol symbol) =>
        symbol.Locations.FirstOrDefault()?.SourceTree is { } tree && DomainTypes.IsTestCode(options, tree);

    public static INamedTypeSymbol? Implemented(ITypeSymbol type, string contract) =>
        type.AllInterfaces.FirstOrDefault(each => each.OriginalDefinition.ToDisplayString() == contract);

    public static bool IsHandler(ITypeSymbol? type) =>
        type is { TypeKind: TypeKind.Class } && (Implemented(type, CommandHandler) is not null || Implemented(type, QueryHandler) is not null);

    public static bool IsUseCase(ITypeSymbol? type) => type is not null && type.AllInterfaces.Any(each => each.ToDisplayString() == UseCase);

}
