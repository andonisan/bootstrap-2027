using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.BuildingBlocks.Http;

public sealed class IdempotencyKeyMetadata;

public static class IdempotencyExtensions
{
    public const string Header = "Idempotency-Key";
    public const string ReplayedHeader = "Idempotent-Replayed";
    public const string ReusedType = "urn:bootstrap:idempotency-key-reused";

    public static RouteHandlerBuilder WithIdempotencyKey<TContext, TRequest>(this RouteHandlerBuilder endpoint)
        where TContext : DbContext
        where TRequest : notnull =>
        endpoint.WithMetadata(new IdempotencyKeyMetadata()).AddEndpointFilter<RouteHandlerBuilder, IdempotencyFilter<TContext, TRequest>>();

    public static ModelBuilder AddIdempotentRequests(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdempotentRequest>(request =>
        {
            request.ToTable("IdempotentRequests");
            request.HasKey(stored => new { stored.Caller, stored.Key });
            request.Property(stored => stored.Caller).HasMaxLength(IdempotentRequest.CallerMaxLength);
            request.Property(stored => stored.Key).HasMaxLength(IdempotentRequest.KeyMaxLength);
            request.Property(stored => stored.Fingerprint).HasMaxLength(IdempotentRequest.FingerprintLength).IsFixedLength().IsUnicode(false);
            request.Property(stored => stored.Location).HasMaxLength(IdempotentRequest.LocationMaxLength);
        });
        return modelBuilder;
    }
}
