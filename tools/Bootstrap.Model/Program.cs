using System.Text.Json;
using Bootstrap.Model;

// Usage: dotnet run --project tools/Bootstrap.Model -- [--root <repository>] [--out <file>]
// Writes the code facts as JSON to --out, or to stdout. Exit 1 when the code does not compile or a fact is missing.
var root = Path.GetFullPath(Option(args, "--root") ?? Repository.FindRoot(Directory.GetCurrentDirectory()));
var output = Option(args, "--out");
try
{
    var facts = await Extractor.ExtractAsync(new Repository(root), CancellationToken.None);
    var json = JsonSerializer.Serialize(facts, Repository.Json) + "\n";
    if (output is null)
        Console.Out.Write(json);
    else
        await File.WriteAllTextAsync(output, json);
    return 0;
}
catch (ExtractionException error)
{
    await Console.Error.WriteLineAsync($"Bootstrap.Model: {error.Message}");
    return 1;
}

static string? Option(string[] args, string name)
{
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
