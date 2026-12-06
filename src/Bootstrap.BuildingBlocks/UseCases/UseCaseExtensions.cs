using System.Reflection;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>Registers the handlers and maps the routes of a module's use cases, by the module's assembly.</summary>
public static class UseCaseExtensions
{
    /// <summary>
    /// Each handler of <paramref name="module"/> behind its decorators, in this order: telemetry, then validation (commands
    /// only), then the handler. The endpoint gets the telemetry decorator. Also every FluentValidation validator of the
    /// assembly. A handler whose request is not in a use case with a name fails here, at startup.
    /// </summary>
    public static IServiceCollection AddUseCases(this IServiceCollection services, Assembly module)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<UseCaseTelemetry>();
        foreach (var validator in AssemblyScanner.FindValidatorsInAssembly(module, includeInternalTypes: true))
            services.AddSingleton(validator.InterfaceType, validator.ValidatorType);

        foreach (var (contract, handler) in HandlersOf(module))
        {
            _ = UseCaseTelemetry.NameOf(contract.GetGenericArguments()[0]);
            var arguments = contract.GetGenericArguments();
            services.AddKeyedScoped(contract, UseCaseKeys.Handler, handler);
            if (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))
            {
                services.AddKeyedScoped(contract, UseCaseKeys.Validated, typeof(CommandValidation<,>).MakeGenericType(arguments));
                services.AddScoped(contract, typeof(CommandTelemetry<,>).MakeGenericType(arguments));
            }
            else
            {
                services.AddScoped(contract, typeof(QueryTelemetry<,>).MakeGenericType(arguments));
            }
        }
        return services;
    }

    /// <summary>The routes of every <see cref="IUseCase"/> of <paramref name="module"/>.</summary>
    public static IEndpointRouteBuilder MapUseCases(this IEndpointRouteBuilder endpoints, Assembly module)
    {
        var map = typeof(UseCaseExtensions).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(UseCaseExtensions), nameof(Map));
        foreach (var useCase in UseCasesOf(module))
            map.MakeGenericMethod(useCase).Invoke(null, [endpoints]);
        return endpoints;
    }

    /// <summary>The classes of <paramref name="module"/> that are a use case.</summary>
    public static IEnumerable<Type> UseCasesOf(Assembly module) =>
        module.GetTypes().Where(type => !type.IsAbstract && typeof(IUseCase).IsAssignableFrom(type)).OrderBy(type => type.FullName, StringComparer.Ordinal);

    /// <summary>Every handler class of <paramref name="module"/> with the closed contract it implements.</summary>
    public static IEnumerable<(Type Contract, Type Handler)> HandlersOf(Assembly module) =>
        from type in module.GetTypes()
        where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
        from contract in type.GetInterfaces()
        where contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) || contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))
        select (contract, type);

    private static void Map<TUseCase>(IEndpointRouteBuilder endpoints)
        where TUseCase : IUseCase =>
        TUseCase.AddRoutes(endpoints);
}
