using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.BuildingBlocks.Modules;

public interface IModule
{
    string Name { get; }

    void Add(IHostApplicationBuilder builder);

    void MapEndpoints(IEndpointRouteBuilder endpoints);

    Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken);

    Task SeedDevelopmentAsync(IServiceProvider services, CancellationToken cancellationToken);
}
