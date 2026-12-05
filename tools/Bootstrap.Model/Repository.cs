using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Bootstrap.Model;

/// <summary>The repository being read: where it is, and how a place in it is written (<c>src/...cs:12</c>).</summary>
internal sealed class Repository(string root)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public string Root { get; } = root;

    public string ServerProject => Path.Combine(Root, "src", "Bootstrap.Server", "Bootstrap.Server.csproj");

    public string AppHostProject => Path.Combine(Root, "src", "Bootstrap.AppHost", "Bootstrap.AppHost.csproj");

    public string Relative(string path) => Path.GetRelativePath(Root, path).Replace('\\', '/');

    public string At(Location location)
    {
        var span = location.GetLineSpan();
        return $"{Relative(span.Path)}:{span.StartLinePosition.Line + 1}";
    }

    /// <summary>The line of a call's name, so each call of a fluent chain gets its own line.</summary>
    public string At(InvocationExpressionSyntax call) =>
        At(call.Expression is MemberAccessExpressionSyntax access ? access.Name.GetLocation() : call.GetLocation());

    public string At(ISymbol symbol) => symbol.Locations.FirstOrDefault(location => location.IsInSource) is { } location ? At(location) : symbol.ToDisplayString();

    /// <summary>The module a file belongs to: the folder under <c>src/Modules/</c>, or null.</summary>
    public string? ModuleOf(string? path)
    {
        if (path is null)
            return null;
        var parts = Relative(path).Split('/');
        return parts.Length > 3 && parts[0] == "src" && parts[1] == "Modules" ? parts[2] : null;
    }

    public string? ModuleOf(ISymbol symbol) => ModuleOf(symbol.Locations.FirstOrDefault(location => location.IsInSource)?.SourceTree?.FilePath);

    public static string FindRoot(string from)
    {
        for (var dir = new DirectoryInfo(from); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Bootstrap.slnx")))
                return dir.FullName;
        }
        throw new ExtractionException($"no Bootstrap.slnx above {from}: pass --root");
    }
}

/// <summary>The code cannot be read into a model: it does not load, does not compile, or lacks a fact the model needs.</summary>
internal sealed class ExtractionException(string message) : Exception(message);

internal static class Required
{
    /// <summary>The value, or an <see cref="ExtractionException"/> that says which fact is missing.</summary>
    public static T OrFail<T>(this T? value, string fact) where T : class =>
        value ?? throw new ExtractionException($"The model needs {fact}, and the code does not give it.");
}
