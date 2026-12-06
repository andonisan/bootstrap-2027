using Microsoft.CodeAnalysis;

namespace Bootstrap.Model;

internal static class Docs
{
    private const string DescriptionAttribute = "System.ComponentModel.DescriptionAttribute";

    public static string? Summary(ISymbol symbol) =>
        symbol.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == DescriptionAttribute)
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as string)
            .FirstOrDefault(text => !string.IsNullOrWhiteSpace(text));
}
