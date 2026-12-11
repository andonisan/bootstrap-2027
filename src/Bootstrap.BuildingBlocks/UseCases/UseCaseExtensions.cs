using System.Reflection;
using Bootstrap.BuildingBlocks.Http;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bootstrap.BuildingBlocks.UseCases;

public static class UseCaseExtensions
{
    public static IServiceCollection AddUseCases(this IServiceCollection services, Assembly module)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<RuleTelemetry>();
        services.TryAddSingleton<UseCaseTelemetry>();
        foreach (var validator in AssemblyScanner.FindValidatorsInAssembly(module, includeInternalTypes: true))
            services.AddSingleton(validator.InterfaceType, validator.ValidatorType);

        foreach (var (contract, handler) in HandlersOf(module))
        {
            FailUnlessNamed(contract);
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

    public static IEndpointRouteBuilder MapUseCases(this IEndpointRouteBuilder endpoints, Assembly module)
    {
        var map = typeof(UseCaseExtensions).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(UseCaseExtensions), nameof(Map));
        foreach (var useCase in UseCasesOf(module))
            map.MakeGenericMethod(useCase).Invoke(null, [endpoints]);
        return endpoints;
    }

    public static IEnumerable<Type> UseCasesOf(Assembly module) =>
        module.GetTypes().Where(type => !type.IsAbstract && typeof(IUseCase).IsAssignableFrom(type)).OrderBy(type => type.FullName, StringComparer.Ordinal);

    public static IEnumerable<(Type Contract, Type Handler)> HandlersOf(Assembly module) =>
        from type in module.GetTypes()
        where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
        from contract in type.GetInterfaces()
        where contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>) || contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>))
        select (contract, type);

    private static void FailUnlessNamed(Type contract) => _ = UseCaseTelemetry.NameOf(contract.GetGenericArguments()[0]);

    private static void Map<TUseCase>(IEndpointRouteBuilder endpoints)
        where TUseCase : IUseCase =>
        TUseCase.AddRoutes(endpoints);
}
