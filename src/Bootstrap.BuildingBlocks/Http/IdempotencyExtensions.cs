using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.BuildingBlocks.Http;

/// <summary>Marks an endpoint that takes an <c>Idempotency-Key</c>, for the OpenAPI document.</summary>
public sealed class IdempotencyKeyMetadata;

/// <summary>
/// The <c>Idempotency-Key</c> header on a creating POST (draft-ietf-httpapi-idempotency-key-header): see
/// <see cref="IdempotencyFilter{TContext, TRequest}"/>. A request without the header runs as before.
/// </summary>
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
