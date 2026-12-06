namespace Bootstrap.BuildingBlocks.Http;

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

    public string Caller { get; private set; }

    public string Key { get; private set; }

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
