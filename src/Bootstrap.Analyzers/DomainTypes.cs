using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers;

/// <summary>What the DDD and CQS rules recognise: a module's domain namespace, entities, value objects and Result.</summary>
internal static class DomainTypes
{
    public const string Entity = "Bootstrap.BuildingBlocks.Domain.Entity";
    public const string AggregateRoot = "Bootstrap.BuildingBlocks.Domain.AggregateRoot";
    public const string ValueObject = "Bootstrap.BuildingBlocks.Domain.IValueObject";
    public const string Result = "Bootstrap.BuildingBlocks.Results.Result";

    private static readonly Regex DomainNamespace = new(@"^Bootstrap\.Modules\.[A-Za-z0-9_]+\.Domain(\..+)?$", RegexOptions.CultureInvariant, System.TimeSpan.FromSeconds(1));

    public static bool IsInModuleDomain(INamedTypeSymbol type) => DomainNamespace.IsMatch(type.ContainingNamespace?.ToDisplayString() ?? string.Empty);

    public static bool IsValueObject(INamedTypeSymbol type) => type.AllInterfaces.Any(i => i.ToDisplayString() == ValueObject);

    public static bool DerivesFrom(ITypeSymbol? type, string baseName)
    {
        for (var current = type?.BaseType; current is not null; current = current.BaseType)
        {
            if (current.ToDisplayString() == baseName)
                return true;
        }
        return false;
    }

    /// <summary>Whether the type is <c>Result&lt;T&gt;</c> of the building blocks.</summary>
    public static bool IsResult(ITypeSymbol? type) =>
        type is INamedTypeSymbol { IsGenericType: true } named
        && named.ContainingNamespace?.ToDisplayString() + "." + named.Name == Result;

    public static bool IsTestCode(AnalyzerOptions options, SyntaxTree tree) =>
        options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue(Rules.TestCodeOption, out var value)
        && string.Equals(value, "true", System.StringComparison.OrdinalIgnoreCase);
}
