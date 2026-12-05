namespace Bootstrap.Analyzers.Tests;

public sealed class NoSwallowedExceptionTests
{
    private const string Header = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using Microsoft.Extensions.Logging;
        """;

    private static Task<string[]> Run(string body, string returnType = "object?") =>
        AnalyzerRunner.DiagnosticIdsAsync(new NoSwallowedExceptionAnalyzer(), $$"""
            {{Header}}
            class C
            {
                ILogger _log = null!;
                {{returnType}} M()
                {
                    try { return Load(); }
                    {{body}}
                }
                static dynamic Load() => throw new InvalidOperationException();
            }
            """);

    [Theory]
    [InlineData("catch (Exception) { return null; }", "object?")]
    [InlineData("catch { return default; }", "object?")]
    [InlineData("catch (Exception) { return default(object); }", "object?")]
    [InlineData("catch (Exception) { return false; }", "bool")]
    [InlineData("catch (Exception) { return []; }", "List<int>")]
    [InlineData("catch (Exception) { return new List<int>(); }", "List<int>")]
    [InlineData("catch (Exception) { return new(); }", "List<int>")]
    [InlineData("catch (Exception) { return Array.Empty<int>(); }", "int[]")]
    [InlineData("catch (Exception) { return Enumerable.Empty<int>(); }", "IEnumerable<int>")]
    public async Task A_catch_that_only_returns_a_default_is_reported(string body, string returnType)
    {
        Assert.Equal(["BOOT002"], await Run(body, returnType));
    }

    [Theory]
    [InlineData("catch (Exception e) { _log.LogError(\"failed: {Message}\", e.Message); throw; }")]
    [InlineData("catch (InvalidOperationException) { _log.LogWarning(\"failed\"); throw; }")]
    public async Task A_catch_that_logs_without_the_exception_is_reported(string body)
    {
        Assert.Equal(["BOOT002"], await Run(body));
    }

    [Theory]
    [InlineData("catch (Exception e) { _log.LogError(e, \"failed\"); throw; }")]
    [InlineData("catch (InvalidOperationException e) { _log.LogError(e, \"failed\"); return null; }")]
    [InlineData("catch (InvalidOperationException) { return 42; }")]
    [InlineData("catch (InvalidOperationException) { return new List<int> { 1 }; }", "List<int>")]
    [InlineData("catch (InvalidOperationException) { return new Uri(\"https://example.com\"); }")]
    [InlineData("catch (InvalidOperationException e) { throw new ArgumentException(\"bad\", e); }")]
    public async Task A_catch_that_handles_or_rethrows_is_not_reported(string body, string returnType = "object?")
    {
        Assert.Empty(await Run(body, returnType));
    }
}
