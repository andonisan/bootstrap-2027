using System.Diagnostics;
using System.Text.Json;

namespace Bootstrap.BuildingBlocks.Messaging;

public sealed class OutboxMessage
{
    public const int TypeMaxLength = 256;
    public const int ErrorMaxLength = 2000;
    public const int OrderingKeyMaxLength = 100;

    public const int TraceParentMaxLength = 55;

    public const int TraceStateMaxLength = 512;

    private OutboxMessage(Guid id, string type, string payload, DateTimeOffset occurredAt, string? orderingKey)
    {
        Id = id;
        Type = type;
        Payload = payload;
        OccurredAt = occurredAt;
        NextAttemptAt = occurredAt;
        OrderingKey = orderingKey;
    }

    public Guid Id { get; private set; }

    public string Type { get; private set; }

    public string Payload { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string? OrderingKey { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public DateTimeOffset? FailedAt { get; private set; }

    public string? LastError { get; private set; }

    public string? TraceParent { get; private set; }

    public string? TraceState { get; private set; }

    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        var type = integrationEvent.GetType();
        var message = new OutboxMessage(
            integrationEvent.Id, IntegrationEventName.Of(type), JsonSerializer.Serialize(integrationEvent, type, IntegrationEventName.Json), integrationEvent.OccurredAt,
            OrderingKeyOf(integrationEvent, type));
        message.TraceFrom(Activity.Current);
        return message;
    }

    private static string? OrderingKeyOf(IIntegrationEvent integrationEvent, Type type) =>
        integrationEvent.OrderingKey is { Length: > OrderingKeyMaxLength }
            ? throw new ArgumentException($"The ordering key of {type.Name} is longer than {OrderingKeyMaxLength} characters.", nameof(integrationEvent))
            : integrationEvent.OrderingKey;

    private void TraceFrom(Activity? creation)
    {
        if (creation is not { IdFormat: ActivityIdFormat.W3C })
            return;
        TraceParent = creation.Id;
        TraceState = creation.TraceStateString is { Length: <= TraceStateMaxLength } state ? state : null;
    }

    public void MarkProcessed(DateTimeOffset now)
    {
        Attempts++;
        ProcessedAt = now;
        LastError = null;
    }

    public void MarkFailed(Exception error, DateTimeOffset now, OutboxOptions options)
    {
        RecordAttempt(error);
        if (Attempts >= options.MaxAttempts)
            FailedAt = now;
        else
            NextAttemptAt = now + options.DelayAfter(Attempts);
    }

    public void MarkPoisoned(Exception error, DateTimeOffset now)
    {
        RecordAttempt(error);
        FailedAt = now;
    }

    private void RecordAttempt(Exception error)
    {
        Attempts++;
        var message = $"{error.GetType().Name}: {error.Message}";
        LastError = message[..Math.Min(message.Length, ErrorMaxLength)];
    }
}
