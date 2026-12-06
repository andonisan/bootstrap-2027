using Microsoft.AspNetCore.Routing;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>
/// One use case of a module, in one file: its route, its request, its validator and its handler, nested in a class
/// under <c>Features/&lt;Area&gt;/UseCases/</c>. The module maps every use case of its assembly with
/// <see cref="UseCaseExtensions.MapUseCases"/>.
/// </summary>
public interface IUseCase
{
    static abstract void AddRoutes(IEndpointRouteBuilder endpoints);
}
