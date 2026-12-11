using Microsoft.CodeAnalysis;

namespace Bootstrap.Analyzers;

internal static class Rules
{
    public const string CompositionRootOption = "bootstrap_composition_root";
    public const string TestCodeOption = "bootstrap_test_code";
    public const string TodayOption = "build_property.BootstrapToday";
    public const int CommentDaysAhead = 90;

    private static string Practice(string id) => $"https://github.com/andonisan/bootstrap-2027/blob/main/docs/practices/{id}.md";

    public static readonly DiagnosticDescriptor NoServiceProviderInjection = new(
        "BOOT001",
        "Do not inject IServiceProvider",
        "'{0}' takes an IServiceProvider in its constructor; inject the services it needs instead",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("own-analyzers-for-own-conventions"),
        description: "A service locator hides a type's dependencies. Only composition-root code may take IServiceProvider; .editorconfig marks those files with bootstrap_composition_root = true.");

    public static readonly DiagnosticDescriptor NoSwallowedException = new(
        "BOOT002",
        "Do not swallow an exception",
        "{0}",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("own-analyzers-for-own-conventions"),
        description: "A catch that only returns a default value, or logs without the exception, hides the failure and its stack trace.");

    public static readonly DiagnosticDescriptor IntegrationEventOwnership = new(
        "BOOT003",
        "Only the module that declares an integration event publishes it",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("only-the-owner-creates-its-events"),
        description: "An integration event is declared in Bootstrap.Modules.<Name>.Contracts, and only Bootstrap.Modules.<Name> may create one, with new or with a with expression. Other modules receive it from the outbox. Test code may create events; .editorconfig marks it with bootstrap_test_code = true.");

    public static readonly DiagnosticDescriptor CommentsExpire = new(
        "BOOT004",
        "A comment starts with the day it expires",
        "{0}",
        "Maintainability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("comments-expire"),
        description: "Names and tests say what the code does, and decisions, practice sheets and commits say why. The only comment allowed is a temporary one that starts with 'until YYYY-MM-DD: reason', at most 90 days after the build's day (the BootstrapToday property). Past that day the build fails, as a release flag past its remove-by day does.");

    public static readonly DiagnosticDescriptor NoPragmaWarningDisable = new(
        "BOOT005",
        "A warning is suppressed with its justification, not with #pragma",
        "#pragma warning disable hides its reason in a comment; use [SuppressMessage(..., Justification = \"...\")] or a severity in .editorconfig",
        "Maintainability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("comments-expire"),
        description: "A suppression carries its reason as data: the Justification of a SuppressMessage attribute, or a severity in .editorconfig whose reason is in a decision. A #pragma warning disable could only carry it in a comment.");

    public static readonly DiagnosticDescriptor MetricLabelsFromTheCode = new(
        "BOOT006",
        "A metric label takes a value from the code",
        "The label value '{0}' does not come from the code; a value from a request would make a time series per user",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("telemetry-against-a-catalog"),
        description: "The tags passed to Add of a Counter or an UpDownCounter, or to Record of a Histogram or a Gauge, are written at the call as KeyValuePair or TagList entries, and each value comes from the code: a constant, an enum, a static readonly field, a local assigned only those, a method of the same type that only returns them, or the Text of a RuleCode, which CQS017 keeps constant. Any other parameter, property or value read from a request is reported.");

    public static readonly DiagnosticDescriptor OptionsValidatedOnStart = new(
        "OPT001",
        "Options are validated when the app starts",
        "'AddOptions<{0}>' has no ValidateOnStart; add it so a wrong setting stops the app at startup instead of failing at its first use",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("fail-at-startup"),
        description: "Every AddOptions<T>() chain, with BindConfiguration or not, ends with ValidateOnStart, so a missing or wrong value is reported once, at startup.");

    public static readonly DiagnosticDescriptor NoPrimitivesInTheDomain = new(
        "DDD001",
        "The domain speaks in its own types",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("no-primitives-in-the-domain"),
        description: "In Bootstrap.Modules.<Name>.Domain, no non-private member of an entity, an aggregate or a domain event uses string, Guid, bool, a number, a date, a time or a TimeSpan: it uses a typed id, a value object or an enum. A value object (IValueObject) wraps its primitive and exposes it through Value; constants are exempt.");

    public static readonly DiagnosticDescriptor ThroughTheAggregateRoot = new(
        "DDD002",
        "A child entity changes only through its aggregate root",
        "{0}",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-door-per-aggregate"),
        description: "A method of an entity that is not an aggregate root (it derives Entity but not AggregateRoot) may be called only from its own namespace, where the aggregate root lives. Outside it, change the entity through a method of the root. Test code is exempt.");

    public static readonly DiagnosticDescriptor NoDiscardOnResult = new(
        "CQS010",
        "A switch over a Result has an arm per case",
        "The switch over '{0}' has a discard or default arm; name the value, the Error and null instead, so a new case breaks the build",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("errors-as-values"),
        description: "A switch over Result<T> has an arm for the value, one for Error (or one per kind of error) and one for null, the default Result. A discard arm or a default label would swallow a case added later.");

    public static readonly DiagnosticDescriptor EndpointsTranslateResults = new(
        "CQS011",
        "An endpoint never returns a Result",
        "The endpoint returns '{0}'; translate it with ToHttp, because ASP.NET Core would answer 200 with the union serialized",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("errors-as-values"),
        description: "Result<T> never crosses the wire. An endpoint handler passed to MapGet, MapPost, MapPut, MapPatch, MapDelete or MapMethods returns an IResult, and ToHttp translates a Result into one.");

    private const string UseCases = "Bootstrap.BuildingBlocks.UseCases";

    public static readonly DiagnosticDescriptor OneHandlerPerRequest = new(
        "CQS002",
        "A command or a query has one handler",
        "'{0}' has more than one handler: {1}; the container would give its endpoint the last one registered",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-file-per-use-case"),
        description: "Each type that implements ICommand<T> or IQuery<T> is handled by exactly one class of its module, so the handler its endpoint gets is never a matter of registration order.",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor RequestInsideItsUseCase = new(
        "CQS003",
        "A request and its handler live inside their use case",
        "'{0}' is a {1}; nest it in a class that implements " + UseCases + ".IUseCase, in a namespace Bootstrap.Modules.<Name>.Features.<Area>.UseCases",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-file-per-use-case"),
        description: "A command, a query or a handler is nested in the class of its use case, one file under Features/<Area>/UseCases/. The telemetry names its span after that class's [UseCase], and a reader finds the whole use case in one file.");

    public static readonly DiagnosticDescriptor EndpointInjectsItsHandler = new(
        "CQS004",
        "An endpoint injects its own handler and nothing else",
        "The endpoint of '{0}' takes '{1}'; it takes route values, its Request, a CancellationToken and the handler of its own command or query",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("cross-cutting-in-decorators"),
        description: "An endpoint that reached the DbContext or another service would skip the validation and the telemetry the handler's decorators add. Its delegate takes values bound from the request, types nested in its use case, a CancellationToken and one ICommandHandler or IQueryHandler of a request nested in its use case.");

    public static readonly DiagnosticDescriptor RoutesOnlyInUseCases = new(
        "CQS005",
        "A module maps routes only inside a use case",
        "MapGet, MapPost and the rest are called outside a use case in '{0}'; map the route in the AddRoutes of a class that implements IUseCase",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-file-per-use-case"),
        description: "In Bootstrap.Modules.<Name>, every route is mapped in the AddRoutes of an IUseCase, so each endpoint goes through a handler and its decorators.");

    public static readonly DiagnosticDescriptor EndpointsDeclareAPermission = new(
        "CQS012",
        "An endpoint declares its permission or that it allows anonymous callers",
        "The endpoint of '{0}' declares no permission; chain RequirePermission with a permission of its module, or AllowAnonymous, on its route",
        "Security",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("permissions-denied-by-default"),
        description: "A route mapped in a use case has RequirePermission or AllowAnonymous in its chain, or in the chain of the group it is mapped on. The fallback policy refuses an endpoint that declares neither, so it would answer 403 to everyone.");

    public static readonly DiagnosticDescriptor CreatingEndpointsTakeAnIdempotencyKey = new(
        "CQS013",
        "An endpoint that creates takes an Idempotency-Key",
        "The endpoint of '{0}' answers 201 Created without WithIdempotencyKey; a retried request would create a second one",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("idempotency-key"),
        description: "A route mapped in a use case whose handler answers with TypedResults.Created or Results.Created chains WithIdempotencyKey, so a client that retries after a lost answer gets the first answer back instead of a duplicate.");

    public static readonly DiagnosticDescriptor QueriesDoNotWrite = new(
        "CQS006",
        "A query handler does not write",
        "The query handler '{0}' calls '{1}', which writes; a query reads, and a change is a command",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("command-query-separation"),
        description: "A class that implements IQueryHandler calls no SaveChanges, SaveAsync, Add, AddRange, Attach, Update, UpdateRange, Remove, RemoveRange, ExecuteUpdate or ExecuteDelete.");

    public static readonly DiagnosticDescriptor HandlersLeaveTelemetryToTheDecorator = new(
        "CQS007",
        "A handler leaves spans and metrics to its decorator and its domain events",
        "The handler '{0}' uses '{1}'; its span and duration come from the telemetry decorator, and a business metric from a domain event's handler",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("cross-cutting-in-decorators"),
        description: "A class that implements ICommandHandler or IQueryHandler uses no Activity, ActivitySource, Meter or instrument, and no type named *Telemetry. The decorator opens the use case's span and records its duration; the module's telemetry class is called from the handlers of its domain events (Domain Probe).");

    public static readonly DiagnosticDescriptor HandlersReturnExpectedFailures = new(
        "CQS008",
        "A handler returns its failures",
        "The handler '{0}' throws; return an Error for a failure the business expects, and let a bug throw from below",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("errors-as-values"),
        description: "A class that implements ICommandHandler or IQueryHandler has no throw. An expected failure is an Error in the Result its endpoint translates; an exception there would answer 500. A bug throws from the domain, from OrThrow or from the infrastructure.");

    public static readonly DiagnosticDescriptor CommandsHaveAValidator = new(
        "CQS009",
        "A command has a validator",
        "The command '{0}' has no AbstractValidator<{0}>; add one in its use case, or mark the command [WithoutValidator(\"why\")]",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-source-per-rule"),
        description: "Each type that implements ICommand<T> has a FluentValidation AbstractValidator of it in the same assembly, which the validation decorator runs before the handler. A command whose fields cannot be wrong (typed ids from the route) says why in [WithoutValidator].",
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor SpanTagsAreIds = new(
        "CQS014",
        "A span tag is an id",
        "'{0}' is a [SpanTag] of type '{1}'; tag an enum, a Guid or a typed id (a value object named *Id or *Key), never text the user typed",
        "Security",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("telemetry-against-a-catalog"),
        description: "The telemetry decorator copies each [SpanTag] property of a command or a query to its span before the validation runs. So the property is an enum, a Guid or a typed id: a value object (IValueObject<TSelf, TValue>) whose name ends in Id or Key. A string or another value object may carry a name, a mail address or whatever the user typed.");

    public static readonly DiagnosticDescriptor ValidatorsCallTheFactory = new(
        "CQS015",
        "A use case's validator only calls the value object's factory",
        "The validator of '{0}' calls '{1}'; write the rule in the value object's factory and call it with RuleFor(...).Creates(Factory)",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("one-source-per-rule"),
        description: "An AbstractValidator of a command or a query calls RuleFor, and Creates right after it, and no other FluentValidation method. The rule is written once, in the factory of the value object the handler creates too.");

    public static readonly DiagnosticDescriptor UseCasesSaveWithSaveAsync = new(
        "CQS016",
        "A use case saves with SaveAsync",
        "'{0}' calls '{1}' inside a use case; save with SaveAsync, which turns a concurrency conflict into the use case's Error",
        "Reliability",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("optimistic-concurrency-per-aggregate"),
        description: "Code in a namespace Bootstrap.Modules.<Name>.Features.<Area>.UseCases never calls SaveChanges or SaveChangesAsync of a DbContext. SaveAsync saves, catches the DbUpdateConcurrencyException of a stale version, clears the change tracker and returns the conflict as an Error, which the endpoint answers with a 409.");

    public static readonly DiagnosticDescriptor RuleCodesAreConstants = new(
        "CQS017",
        "A rule code is a constant in a static readonly field",
        "This RuleCode is created {0}; declare it as a static readonly field initialized from a constant",
        "Design",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: Practice("telemetry-against-a-catalog"),
        description: "A RuleCode is created only in the initializer of a static readonly field, from a constant text, such as the Rules class of a module's errors. So the rule codes are a closed set the code declares, and BOOT006 takes the Text of any RuleCode as a metric label. Test code may create one anywhere.");
}
