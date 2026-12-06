using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers;

/// <summary>
/// DDD001. Every type in a module's Domain namespace that is not static, an enum, an interface or a value object is an
/// entity, an aggregate or a domain event. None of its non-private members (properties, fields, method parameters and
/// returns, constructor parameters) uses a primitive, even inside a nullable, an array or a generic argument.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NoPrimitivesInTheDomainAnalyzer : DiagnosticAnalyzer
{
    private static readonly HashSet<string> Primitives =
    [
        "string", "bool", "char", "byte", "sbyte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "decimal",
        "System.Guid", "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly", "System.TimeSpan",
    ];

    private static readonly HashSet<string> ObjectMembers = ["ToString", "Equals", "GetHashCode"];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rules.NoPrimitivesInTheDomain];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(Analyze, SymbolKind.NamedType);
    }

    private static void Analyze(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.IsStatic || type.TypeKind is not (TypeKind.Class or TypeKind.Struct)
            || !DomainTypes.IsInModuleDomain(type) || DomainTypes.IsValueObject(type))
        {
            return;
        }

        foreach (var member in type.GetMembers().Where(IsChecked))
        {
            foreach (var (what, used) in Uses(member))
            {
                if (Primitive(used) is not { } primitive)
                    continue;
                var location = member.Locations.FirstOrDefault();
                if (location is null)
                    continue;
                context.ReportDiagnostic(Diagnostic.Create(Rules.NoPrimitivesInTheDomain, location,
                    $"'{type.Name}.{member.Name}' {what} {primitive}; use a typed id, a value object or an enum"));
            }
        }
    }

    private static bool IsChecked(ISymbol member) =>
        !member.IsImplicitlyDeclared && member.DeclaredAccessibility != Accessibility.Private && IsCheckedKind(member);

    private static bool IsCheckedKind(ISymbol member) => member switch
    {
        IFieldSymbol field => !field.IsConst,
        IPropertySymbol => true,
        IMethodSymbol { MethodKind: MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.EventAdd or MethodKind.EventRemove } => false,
        IMethodSymbol method => !(method.IsOverride && ObjectMembers.Contains(method.Name)),
        _ => false,
    };

    private static IEnumerable<(string What, ITypeSymbol Type)> Uses(ISymbol member)
    {
        switch (member)
        {
            case IPropertySymbol property:
                yield return ("is", property.Type);
                foreach (var parameter in property.Parameters)
                    yield return ($"takes '{parameter.Name}' as", parameter.Type);
                break;
            case IFieldSymbol field:
                yield return ("is", field.Type);
                break;
            case IMethodSymbol method:
                if (!method.ReturnsVoid)
                    yield return ("returns", method.ReturnType);
                foreach (var parameter in method.Parameters)
                    yield return ($"takes '{parameter.Name}' as", parameter.Type);
                break;
        }
    }

    /// <summary>The primitive a type is or carries: <c>string</c>, <c>Guid?</c>, <c>DateOnly[]</c>, <c>IReadOnlyList&lt;string&gt;</c>.</summary>
    private static string? Primitive(ITypeSymbol type)
    {
        if (type is IArrayTypeSymbol array)
            return Primitive(array.ElementType);
        var name = type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat.WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes));
        if (type is not INamedTypeSymbol named)
            return null;
        if (Primitives.Contains(named.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat.WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.UseSpecialTypes))))
            return name;
        if (Primitives.Contains(named.ContainingNamespace?.ToDisplayString() + "." + named.Name))
            return name;
        return named.TypeArguments.Select(Primitive).FirstOrDefault(found => found is not null);
    }
}
