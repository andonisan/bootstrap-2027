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

namespace Bootstrap.BuildingBlocks.Http;

/// <summary>
/// The first request with a key runs the command and stores the key, a fingerprint of the request and the response, in the
/// command's own transaction; a failed command stores nothing. A retry with the same key and body gets the stored response
/// and the command does not run again; the same key with another body is a 422. A duplicate sent while the first runs
/// waits on its row and then gets its response.
/// </summary>
public sealed class IdempotencyFilter<TContext, TRequest>(TContext db, ICaller caller, TimeProvider clock, IOptions<JsonOptions> json) : IEndpointFilter
    where TContext : DbContext
    where TRequest : notnull
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!http.Request.Headers.TryGetValue(IdempotencyExtensions.Header, out var values))
            return await next(context);
        if (values is not [{ Length: > 0 and <= IdempotentRequest.KeyMaxLength } key])
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                [IdempotencyExtensions.Header] = [$"Send one {IdempotencyExtensions.Header} of 1 to {IdempotentRequest.KeyMaxLength} characters."],
            });

        var serializer = json.Value.SerializerOptions;
        var who = caller.UserId ?? "";
        var fingerprint = IdempotentResponses.Fingerprint(http.Request, context.Arguments.OfType<TRequest>().Single(), serializer);
        if (await FindAsync(who, key, http.RequestAborted) is { } stored)
            return IdempotentResponses.Replay(http, stored, fingerprint);

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async cancellationToken =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            var claimed = new IdempotentRequest(who, key, fingerprint, clock.GetUtcNow());
            db.Add(claimed);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException error) when (SqlServerErrors.IsDuplicateKey(error)) // The same key's first request committed while this one waited on its row.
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

/// <summary>What the filter reads from a request and a result, and how it answers from a stored response.</summary>
internal static class IdempotentResponses
{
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

    /// <summary>The status, location and body of a 2xx result; null for anything else, which is not stored.</summary>
    public static (int Status, string? Location, string? Body)? Succeeded(object? result, JsonSerializerOptions json)
    {
        var inner = result is INestedHttpResult { Result: var wrapped } ? wrapped : result;
        return inner is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 and int status } success
            ? (status, LocationOf(success), BodyOf(success, json))
            : null;
    }

    // Created<T> and Accepted<T> keep the location on a property of their own.
    private static string? LocationOf(IStatusCodeHttpResult result) =>
        result.GetType().GetProperty("Location")?.GetValue(result) as string;

    private static string? BodyOf(IStatusCodeHttpResult result, JsonSerializerOptions json) =>
        (result as IValueHttpResult)?.Value is { } value ? JsonSerializer.Serialize(value, value.GetType(), json) : null;
}
