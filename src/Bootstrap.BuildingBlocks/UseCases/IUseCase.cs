using Microsoft.AspNetCore.Routing;

namespace Bootstrap.BuildingBlocks.UseCases;

public interface IUseCase
{
    static abstract void AddRoutes(IEndpointRouteBuilder endpoints);
}
