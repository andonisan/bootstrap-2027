using Microsoft.CodeAnalysis;

namespace Bootstrap.Analyzers;

internal static class Rules
{
    public const string CompositionRootOption = "bootstrap_composition_root";
    public const string TestCodeOption = "bootstrap_test_code";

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

    public static readonly DiagnosticDescriptor IntegrationEventOwnership = new(
        "BOOT003",
        "Only the module that declares an integration event publishes it",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "An integration event is declared in Bootstrap.Modules.<Name>.Contracts, and only Bootstrap.Modules.<Name> may create one, with new or with a with expression. Other modules receive it from the outbox. Test code may create events; .editorconfig marks it with bootstrap_test_code = true.");
}
