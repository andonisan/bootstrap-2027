using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;

namespace Bootstrap.Model;

/// <summary>The <c>summary</c> of a symbol's XML doc as one line of text, with <c>see cref</c> as the name it points to.</summary>
internal static class Docs
{
    public static string? Summary(ISymbol symbol)
    {
        var xml = symbol.GetDocumentationCommentXml();
        if (string.IsNullOrWhiteSpace(xml))
            return null;
        var summary = XElement.Parse(xml).Element("summary");
        if (summary is null)
            return null;
        var text = new StringBuilder();
        foreach (var node in summary.Nodes())
            text.Append(Render(node));
        return string.Join(' ', text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Render(XNode node) => node switch
    {
        XText text => text.Value,
        XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("cref") is { } cref => ShortName(cref.Value),
        XElement element => element.Value,
        _ => string.Empty,
    };

    private static string ShortName(string cref)
    {
        var name = cref.Contains(':', StringComparison.Ordinal) ? cref[(cref.IndexOf(':', StringComparison.Ordinal) + 1)..] : cref;
        var withoutParameters = name.Split('(')[0];
        var parts = withoutParameters.Split('.');
        return parts.Length > 1 && cref.StartsWith("M:", StringComparison.Ordinal) ? $"{parts[^2]}.{parts[^1]}" : parts[^1];
    }
}
