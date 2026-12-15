using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.RateLimiting;
using Bootstrap.Modules.Flags.Domain;
using Bootstrap.Modules.Flags.Persistence;
using Bootstrap.Modules.Flags.Telemetry;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.Modules.Flags.Features.Flags.UseCases;

[UseCase("flags.flag.change")]
internal sealed class ChangeFlag : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints) =>
        endpoints.MapPut("/api/admin/flags/{key}", async (string key, [FromHeader(Name = "If-Match")] string? ifMatch, Request request, ICommandHandler<Command, FlagView> handler, CancellationToken ct) =>
                (await handler.HandleAsync(new Command(key, request.State, request.Roles, request.Users, request.Percentage, ifMatch), ct)).ToHttp(flag => TypedResults.Ok(flag)))
            .WithTags("Flags").RequirePermission(FlagsPermissions.Manage).RequireSensitiveRateLimit()
            .WithName("ChangeFlag").WithSummary("Sets the state and the audience of an ops or permission flag. If-Match carries the version read; a stale one is a 409 whose current member is the flag as it is now.")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed record Request([property: MaxText(16)] string? State, string[]? Roles, string[]? Users, int? Percentage);

    internal sealed record Command(string Key, string? State, string[]? Roles, string[]? Users, int? Percentage, string? IfMatch) : ICommand<FlagView>
    {
        [SpanTag(FlagsTelemetry.KeyTag)]
        public FlagKey? Flag => FlagKey.Create(Key) is FlagKey flag ? flag : null;
    }

    internal sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(command => command.Key).Creates(FlagKey.Create);
            RuleFor(command => command.State).Creates(FlagChoice.StateOf);
            RuleFor(command => command.Roles).Creates(roles => RoleList.Create(roles, Roles.All));
            RuleFor(command => command.Users).Creates(UserList.Create);
            RuleFor(command => command.Percentage).Creates(Rollout.Create);
            RuleFor(command => command.IfMatch).Creates(FlagVersion.Read);
        }
    }

    internal sealed class Handler(
        FeatureFlagCatalog catalog, FlagsDbContext db, FlagStates states, IFlagGate gate, IConfiguration configuration, ICaller caller, TimeProvider clock)
        : ICommandHandler<Command, FlagView>
    {
        public async Task<Result<FlagView>> HandleAsync(Command command, CancellationToken cancellationToken)
        {
            if (catalog.Find(command.Key) is not { } flag)
                return FlagsErrors.NotFound;
            if (!flag.HasStoredState)
                return FlagsErrors.InConfiguration;
            return await Choose(command).ThenAsync(async choice =>
            {
                var changed = await ChangeAsync(command, choice, cancellationToken);
                if (changed is Error.Conflict conflict)
                    return (Error)(conflict with { Current = await db.ViewAsync(flag, gate, configuration, cancellationToken) });
                return await changed.ThenAsync(setting => ViewAfterAsync(flag, setting, cancellationToken));
            });
        }

        private Result<(FlagChoice Choice, ChangedBy By, uint Version)> Choose(Command command) =>
            RoleList.Create(command.Roles, Roles.All).Then(roles => UserList.Create(command.Users)
                .Then(users => Rollout.Create(command.Percentage)
                    .Then(rollout => FlagChoice.Create(command.State, new Audience(roles, users, rollout)))))
                .Then(choice => ChangedBy.Create(caller.UserId)
                    .Then(by => FlagVersion.Read(command.IfMatch)
                        .Then<uint, (FlagChoice, ChangedBy, uint)>(version => (choice, by, version))));

        private Task<Result<FlagSetting>> ChangeAsync(Command command, (FlagChoice Choice, ChangedBy By, uint Version) change, CancellationToken cancellationToken) =>
            db.ChangeAsync(FlagKey.Create(command.Key).OrThrow(), change.Version, setting => setting.Change(change.Choice, change.By, ChangedAt.Now(clock)), cancellationToken);

        private async Task<Result<FlagView>> ViewAfterAsync(FeatureFlag flag, FlagSetting setting, CancellationToken cancellationToken)
        {
            await states.ForgetAsync(setting.Key, cancellationToken);
            return await db.ViewAsync(flag, gate, configuration, cancellationToken);
        }
    }
}
