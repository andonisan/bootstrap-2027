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

    public static readonly DiagnosticDescriptor OptionsValidatedOnStart = new(
        "OPT001",
        "Options are validated when the app starts",
        "'AddOptions<{0}>' has no ValidateOnStart; add it so a wrong setting stops the app at startup instead of failing at its first use",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Every AddOptions<T>() chain, with BindConfiguration or not, ends with ValidateOnStart, so a missing or wrong value is reported once, at startup.");

    public static readonly DiagnosticDescriptor NoPrimitivesInTheDomain = new(
        "DDD001",
        "The domain speaks in its own types",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "In Bootstrap.Modules.<Name>.Domain, no non-private member of an entity, an aggregate or a domain event uses string, Guid, bool, a number, a date, a time or a TimeSpan: it uses a typed id, a value object or an enum. A value object (IValueObject) wraps its primitive and exposes it through Value; constants are exempt.");

    public static readonly DiagnosticDescriptor ThroughTheAggregateRoot = new(
        "DDD002",
        "A child entity changes only through its aggregate root",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A method of an entity that is not an aggregate root (it derives Entity but not AggregateRoot) may be called only from its own namespace, where the aggregate root lives. Outside it, change the entity through a method of the root. Test code is exempt.");

    public static readonly DiagnosticDescriptor NoDiscardOnResult = new(
        "CQS010",
        "A switch over a Result names every case",
        "The switch over '{0}' has a discard or default arm; name the value, the Error and null instead, so a new case breaks the build",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "A switch over Result<T> has an arm for the value, one for Error (or one per kind of error) and one for null, the default Result. A discard arm or a default label would swallow a case added later.");

    public static readonly DiagnosticDescriptor EndpointsTranslateResults = new(
        "CQS011",
        "An endpoint never returns a Result",
        "The endpoint returns '{0}'; translate it with ToHttp, because ASP.NET Core would answer 200 with the union serialized",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Result<T> never crosses the wire. An endpoint handler passed to MapGet, MapPost, MapPut, MapPatch, MapDelete or MapMethods returns an IResult, and ToHttp translates a Result into one.");
}
