using System.ComponentModel;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.UseCases;
using Bootstrap.Modules.Flags.Features;
using Bootstrap.Modules.Flags.Persistence;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.FeatureManagement;

namespace Bootstrap.Modules.Flags;

[Description("Flags keeps the state of the ops and permission flags of the catalog in PostgreSQL, for the admin screen to change, with an audit of every change. It replaces the IFeatureDefinitionProvider behind the gate: the gate, the catalog, the kill switch and every endpoint that requires a flag stay as they are.")]
public sealed class FlagsModule : IModule
{
    public string Name => "Flags";

    public void Add(IHostApplicationBuilder builder)
    {
        builder.AddFlagsPersistence();
        builder.Services.AddHybridCache();
        builder.Services.AddSingleton<FlagStates>();
        builder.Services.Replace(ServiceDescriptor.Singleton<IFeatureDefinitionProvider, StoredFlagDefinitions>());
        builder.Services.AddPermission(FlagsPermissions.Manage);
        builder.Services.AddUseCases(typeof(FlagsModule).Assembly);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapUseCases(typeof(FlagsModule).Assembly);

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        FlagsPersistence.MigrateAsync(services, cancellationToken);

    public Task SeedDevelopmentAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
