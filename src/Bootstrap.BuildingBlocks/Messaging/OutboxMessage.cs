using System.Diagnostics;
using System.Text.Json;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>An integration event waiting in a module's outbox table, written in the same transaction as the change.</summary>
public sealed class OutboxMessage
{
    public const int TypeMaxLength = 256;
    public const int ErrorMaxLength = 2000;
    public const int OrderingKeyMaxLength = 100;

    /// <summary>A W3C traceparent: version, trace id, span id and flags.</summary>
    public const int TraceParentMaxLength = 55;

    /// <summary>The length W3C Trace Context asks every vendor to keep; a longer tracestate is not stored.</summary>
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

    /// <summary>The W3C traceparent of the span that raised the event, so its dispatch continues that trace.</summary>
    public string? TraceParent { get; private set; }

    public string? TraceState { get; private set; }

    /// <summary>The message for an event, with the trace context of <see cref="Activity.Current"/> when it is a W3C one.</summary>
    public static OutboxMessage From(IIntegrationEvent integrationEvent)
    {
        var type = integrationEvent.GetType();
        var message = new OutboxMessage(
            integrationEvent.Id, IntegrationEventName.Of(type), JsonSerializer.Serialize(integrationEvent, type, IntegrationEventName.Json), integrationEvent.OccurredAt,
            integrationEvent.OrderingKey is { Length: > OrderingKeyMaxLength } key
                ? throw new ArgumentException($"The ordering key of {type.Name} is longer than {OrderingKeyMaxLength} characters.", nameof(integrationEvent))
                : integrationEvent.OrderingKey);
        if (Activity.Current is { IdFormat: ActivityIdFormat.W3C } creation)
        {
            message.TraceParent = creation.Id;
            message.TraceState = creation.TraceStateString is { Length: <= TraceStateMaxLength } state ? state : null;
        }
        return message;
    }

    public void MarkProcessed(DateTimeOffset now)
    {
        Attempts++;
        ProcessedAt = now;
        LastError = null;
    }

    /// <summary>Records a failed attempt: the next one waits twice as long as the last, and after the last attempt the message is given up.</summary>
    public void MarkFailed(Exception error, DateTimeOffset now, OutboxOptions options)
    {
        RecordAttempt(error);
        if (Attempts >= options.MaxAttempts)
            FailedAt = now;
        else
            NextAttemptAt = now + options.DelayAfter(Attempts);
    }

    /// <summary>Records an attempt that no retry can fix, and gives the message up at once.</summary>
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
