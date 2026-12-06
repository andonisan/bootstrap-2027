using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>Registers the handlers and maps the routes of a module's use cases, by the module's assembly.</summary>
public static class UseCaseExtensions
{
    private static readonly Type[] HandlerContracts = [typeof(ICommandHandler<,>), typeof(IQueryHandler<,>)];

    /// <summary>Each command and query handler of <paramref name="module"/>, scoped, under the contract its endpoint injects.</summary>
    public static IServiceCollection AddUseCases(this IServiceCollection services, Assembly module)
    {
        foreach (var (contract, handler) in HandlersOf(module))
            services.AddScoped(contract, handler);
        return services;
    }

    /// <summary>The routes of every <see cref="IUseCase"/> of <paramref name="module"/>.</summary>
    public static IEndpointRouteBuilder MapUseCases(this IEndpointRouteBuilder endpoints, Assembly module)
    {
        var map = typeof(UseCaseExtensions).GetMethod(nameof(Map), BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(nameof(UseCaseExtensions), nameof(Map));
        foreach (var useCase in module.GetTypes().Where(type => !type.IsAbstract && typeof(IUseCase).IsAssignableFrom(type)).OrderBy(type => type.FullName, StringComparer.Ordinal))
            map.MakeGenericMethod(useCase).Invoke(null, [endpoints]);
        return endpoints;
    }

    /// <summary>Every handler class of <paramref name="module"/> with the closed contract it implements.</summary>
    internal static IEnumerable<(Type Contract, Type Handler)> HandlersOf(Assembly module) =>
        from type in module.GetTypes()
        where type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }
        from contract in type.GetInterfaces()
        where contract.IsGenericType && HandlerContracts.Contains(contract.GetGenericTypeDefinition())
        select (contract, type);

    private static void Map<TUseCase>(IEndpointRouteBuilder endpoints)
        where TUseCase : IUseCase =>
        TUseCase.AddRoutes(endpoints);
}
