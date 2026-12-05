using System.Text.Json;
using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.UnitTests.Messaging;

public sealed class OutboxMessageTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly OutboxOptions Options = new() { MaxAttempts = 3, RetryBaseDelay = TimeSpan.FromSeconds(2) };

    private static OutboxMessage NewMessage() => OutboxMessage.From(new Ping(Guid.CreateVersion7(Now), Now, "hello"));

    [Fact]
    public void A_message_keeps_the_event_id_its_type_name_and_its_json_and_is_due_at_once()
    {
        var ping = new Ping(Guid.CreateVersion7(Now), Now, "hello");

        var message = OutboxMessage.From(ping);

        Assert.Equal(ping.Id, message.Id);
        Assert.Equal(typeof(Ping).FullName, message.Type);
        Assert.Equal(ping, JsonSerializer.Deserialize<Ping>(message.Payload, JsonSerializerOptions.Web));
        Assert.Contains("\"text\":\"hello\"", message.Payload, StringComparison.Ordinal);
        Assert.Equal(Now, message.OccurredAt);
        Assert.Equal(Now, message.NextAttemptAt);
        Assert.Equal(0, message.Attempts);
        Assert.Null(message.ProcessedAt);
        Assert.Null(message.FailedAt);
    }

    [Fact]
    public void A_failure_counts_an_attempt_keeps_the_error_and_waits_before_the_next()
    {
        var message = NewMessage();

        message.MarkFailed(new InvalidOperationException("down"), Now, Options);
        message.MarkFailed(new InvalidOperationException("still down"), Now.AddSeconds(2), Options);

        Assert.Equal(2, message.Attempts);
        Assert.Equal("InvalidOperationException: still down", message.LastError);
        Assert.Equal(Now.AddSeconds(6), message.NextAttemptAt);
        Assert.Null(message.FailedAt);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public void The_last_allowed_failure_gives_the_message_up()
    {
        var message = NewMessage();

        for (var attempt = 0; attempt < Options.MaxAttempts; attempt++)
            message.MarkFailed(new InvalidOperationException("down"), Now, Options);

        Assert.Equal(Now, message.FailedAt);
        Assert.Equal(Options.MaxAttempts, message.Attempts);
    }

    [Fact]
    public void A_poisoned_message_is_given_up_on_its_first_attempt()
    {
        var message = NewMessage();

        message.MarkPoisoned(new PoisonMessageException("The payload of Ping is null."), Now.AddSeconds(1));

        Assert.Equal(1, message.Attempts);
        Assert.Equal(Now.AddSeconds(1), message.FailedAt);
        Assert.Equal("PoisonMessageException: The payload of Ping is null.", message.LastError);
        Assert.Equal(Now, message.NextAttemptAt);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public void A_long_poison_error_is_cut_to_the_column_length()
    {
        var message = NewMessage();

        message.MarkPoisoned(new PoisonMessageException(new string('x', OutboxMessage.ErrorMaxLength)), Now);

        Assert.Equal(OutboxMessage.ErrorMaxLength, message.LastError!.Length);
    }

    [Fact]
    public void A_long_error_is_cut_to_the_column_length()
    {
        var message = NewMessage();

        message.MarkFailed(new InvalidOperationException(new string('x', OutboxMessage.ErrorMaxLength)), Now, Options);

        Assert.Equal(OutboxMessage.ErrorMaxLength, message.LastError!.Length);
        Assert.StartsWith("InvalidOperationException: xx", message.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public void An_error_that_fits_is_kept_whole()
    {
        var message = NewMessage();
        var text = new string('x', OutboxMessage.ErrorMaxLength - "InvalidOperationException: ".Length);

        message.MarkFailed(new InvalidOperationException(text), Now, Options);

        Assert.Equal($"InvalidOperationException: {text}", message.LastError);
    }

    [Fact]
    public void Success_after_a_failure_records_the_time_and_clears_the_error()
    {
        var message = NewMessage();
        message.MarkFailed(new InvalidOperationException("down"), Now, Options);

        message.MarkProcessed(Now.AddSeconds(3));

        Assert.Equal(Now.AddSeconds(3), message.ProcessedAt);
        Assert.Equal(2, message.Attempts);
        Assert.Null(message.LastError);
    }
}
