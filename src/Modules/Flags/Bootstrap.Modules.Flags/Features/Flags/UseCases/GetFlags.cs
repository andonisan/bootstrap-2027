using Bootstrap.BuildingBlocks.Features;
using Bootstrap.Modules.Flags.Persistence;
using Bootstrap.BuildingBlocks.RateLimiting;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.Modules.Flags.Features.Flags.UseCases;

[UseCase("flags.flags.get")]
internal sealed class GetFlags : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/admin/flags", async (IQueryHandler<Query, FlagCatalogView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Query(), ct)).ToHttp(flags => TypedResults.Ok(flags)))
            .WithTags("Flags").RequirePermission(FlagsPermissions.Manage).RequireSensitiveRateLimit()
            .WithName("GetFlags").WithSummary("Every flag of the catalog, in order, with its kind, the states it can take here, its state, its audience, whether the kill switch holds it off, whether it is on for the caller, and its version; and the roles an audience can name.");

    internal sealed record Query : IQuery<FlagCatalogView>;

    /// <summary>The roles an audience can name, and every flag.</summary>
    internal sealed record FlagCatalogView(string[] Roles, FlagView[] Flags);

    internal sealed class Handler(FeatureFlagCatalog catalog, FlagsDbContext db, IFlagGate gate, IConfiguration configuration) : IQueryHandler<Query, FlagCatalogView>
    {
        public async Task<Result<FlagCatalogView>> HandleAsync(Query query, CancellationToken cancellationToken)
        {
            var settings = await db.ReadAllAsync(cancellationToken);
            var flags = new List<FlagView>();
            foreach (var flag in catalog.Flags.OrderBy(flag => flag.Key, StringComparer.Ordinal))
            {
                var stored = flag.HasStoredState && settings.TryGetValue(flag.Key, out var read) ? read : default;
                flags.Add(FlagView.Of(flag, stored.Setting, stored.Version, KillSwitch.IsOn(configuration, flag), await gate.IsOnAsync(flag, cancellationToken)));
            }
            return new FlagCatalogView([.. Roles.All.Order(StringComparer.Ordinal)], [.. flags]);
        }
    }
}
