using System.Net.Mime;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bootstrap.BuildingBlocks.Http;

public sealed class IdempotencyFilter<TContext, TRequest>(TContext db, ICaller caller, TimeProvider clock, IOptions<JsonOptions> json) : IEndpointFilter
    where TContext : DbContext
    where TRequest : notnull
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!http.Request.Headers.TryGetValue(IdempotencyExtensions.Header, out var values))
            return await next(context);
        if (IdempotentResponses.SingleKey(values) is not { } key)
            return IdempotentResponses.InvalidKey();

        var serializer = json.Value.SerializerOptions;
        var who = caller.UserId ?? "";
        var fingerprint = IdempotentResponses.Fingerprint(http.Request, context.Arguments.OfType<TRequest>().Single(), serializer);
        if (await FindAsync(who, key, http.RequestAborted) is { } stored)
            return IdempotentResponses.Replay(http, stored, fingerprint);

        return await ClaimAndRunAsync(context, next, new Claim(who, key, fingerprint), serializer);
    }

    private sealed record Claim(string Who, string Key, string Fingerprint);

    private Task<object?> ClaimAndRunAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next, Claim claim, JsonSerializerOptions serializer)
    {
        var http = context.HttpContext;
        var (who, key, fingerprint) = claim;
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async cancellationToken =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var claimed = new IdempotentRequest(who, key, fingerprint, clock.GetUtcNow());
            db.Add(claimed);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException error) when (PostgresErrors.IsUniqueViolation(error))
            {
                await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();
                return await FindAsync(who, key, cancellationToken) is { } first
                    ? IdempotentResponses.Replay(http, first, fingerprint)
                    : throw new InvalidOperationException($"The {IdempotencyExtensions.Header} row that refused this one is gone.", error);
            }

            var result = await next(context);
            if (IdempotentResponses.Succeeded(result, serializer) is not var (status, location, body))
                return result;
            db.Entry(claimed).State = EntityState.Unchanged;
            claimed.Respond(status, location, body);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }, http.RequestAborted);
    }

    private Task<IdempotentRequest?> FindAsync(string who, string key, CancellationToken cancellationToken) =>
        db.Set<IdempotentRequest>().AsNoTracking().FirstOrDefaultAsync(stored => stored.Caller == who && stored.Key == key, cancellationToken);
}

internal static class IdempotentResponses
{
    public static string? SingleKey(StringValues values) =>
        values is [{ Length: > 0 and <= IdempotentRequest.KeyMaxLength } key] ? key : null;

    public static ValidationProblem InvalidKey() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [IdempotencyExtensions.Header] = [$"Send one {IdempotencyExtensions.Header} of 1 to {IdempotentRequest.KeyMaxLength} characters."],
        });

    public static object Replay(HttpContext http, IdempotentRequest stored, string fingerprint)
    {
        if (!string.Equals(stored.Fingerprint, fingerprint, StringComparison.Ordinal))
            return TypedResults.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, type: IdempotencyExtensions.ReusedType,
                title: $"This {IdempotencyExtensions.Header} was used for another request; send a new key for a new request.");
        http.Response.Headers[IdempotencyExtensions.ReplayedHeader] = "true";
        if (stored.Location is { } location)
            http.Response.Headers.Location = location;
        return TypedResults.Text(stored.Body ?? "", MediaTypeNames.Application.Json, Encoding.UTF8, stored.StatusCode);
    }

    public static string Fingerprint(HttpRequest request, object body, JsonSerializerOptions json)
    {
        var text = $"{request.Method} {request.PathBase}{request.Path}\n{JsonSerializer.Serialize(body, body.GetType(), json)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    public static (int Status, string? Location, string? Body)? Succeeded(object? result, JsonSerializerOptions json)
    {
        var inner = result is INestedHttpResult { Result: var wrapped } ? wrapped : result;
        return inner is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 and int status } success
            ? (status, LocationOf(success), BodyOf(success, json))
            : null;
    }

    private static string? LocationOf(IStatusCodeHttpResult result) =>
        result.GetType().GetProperty("Location")?.GetValue(result) as string;

    private static string? BodyOf(IStatusCodeHttpResult result, JsonSerializerOptions json) =>
        (result as IValueHttpResult)?.Value is { } value ? JsonSerializer.Serialize(value, value.GetType(), json) : null;
}
