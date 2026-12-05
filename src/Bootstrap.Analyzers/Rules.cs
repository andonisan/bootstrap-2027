using Microsoft.CodeAnalysis;

namespace Bootstrap.Analyzers;

internal static class Rules
{
    public const string CompositionRootOption = "bootstrap_composition_root";

    public static readonly DiagnosticDescriptor NoServiceProviderInjection = new(
        "BOOT001",
        "Do not inject IServiceProvider",
        "'{0}' takes an IServiceProvider in its constructor; inject the services it needs instead",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A service locator hides a type's dependencies. Only composition-root code may take IServiceProvider; .editorconfig marks those files with bootstrap_composition_root = true.");

    public static readonly DiagnosticDescriptor NoSwallowedException = new(
        "BOOT002",
        "Do not swallow an exception",
        "{0}",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A catch that only returns a default value, or logs without the exception, hides the failure and its stack trace.");
}
