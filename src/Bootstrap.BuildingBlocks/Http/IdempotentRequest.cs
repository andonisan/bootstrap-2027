namespace Bootstrap.BuildingBlocks.Http;

/// <summary>
/// A request made with an <c>Idempotency-Key</c>, and the response it got: stored in the module's own schema, in the
/// transaction of the command, only when the command succeeded.
/// </summary>
public sealed class IdempotentRequest
{
    public const int CallerMaxLength = 128;
    public const int KeyMaxLength = 100;
    public const int FingerprintLength = 64;
    public const int LocationMaxLength = 2048;

    internal IdempotentRequest(string caller, string key, string fingerprint, DateTimeOffset createdAt)
    {
        Caller = caller;
        Key = key;
        Fingerprint = fingerprint;
        CreatedAt = createdAt;
    }

    /// <summary>The session's user id: the same key from two people is two requests.</summary>
    public string Caller { get; private set; }

    public string Key { get; private set; }

    /// <summary>The SHA-256 of the method, the path and the request body, in hex.</summary>
    public string Fingerprint { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public int StatusCode { get; private set; }

    public string? Location { get; private set; }

    public string? Body { get; private set; }

    internal void Respond(int statusCode, string? location, string? body)
    {
        StatusCode = statusCode;
        Location = location;
        Body = body;
    }
}
