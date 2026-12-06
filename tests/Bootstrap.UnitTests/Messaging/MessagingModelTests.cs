using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bootstrap.UnitTests.Messaging;

public sealed class MessagingModelTests
{
    // A model is cached per context type for the process; without the cache each test builds the model the code describes now.
    private sealed class SqlContext() : DbContext(new DbContextOptionsBuilder<SqlContext>()
        .UseSqlServer("Server=localhost;Database=model-only")
        .EnableServiceProviderCaching(false)
        .Options)
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.AddOutbox().AddInbox();
    }

    private static IEntityType Entity<T>()
    {
        using var db = new SqlContext();
        return db.Model.FindEntityType(typeof(T)) ?? throw new InvalidOperationException($"{typeof(T).Name} is not in the model");
    }

    [Fact]
    public void The_outbox_table_is_keyed_by_the_event_id_and_indexes_what_is_due()
    {
        var outbox = Entity<OutboxMessage>();

        Assert.Equal("OutboxMessages", outbox.GetTableName());
        Assert.Equal([nameof(OutboxMessage.Id)], outbox.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Equal(ValueGenerated.Never, outbox.FindProperty(nameof(OutboxMessage.Id))!.ValueGenerated);
        Assert.Equal(OutboxMessage.TypeMaxLength, outbox.FindProperty(nameof(OutboxMessage.Type))!.GetMaxLength());
        Assert.Equal(OutboxMessage.ErrorMaxLength, outbox.FindProperty(nameof(OutboxMessage.LastError))!.GetMaxLength());
        foreach (var (name, length) in new[] { (nameof(OutboxMessage.TraceParent), 55), (nameof(OutboxMessage.TraceState), 512) })
        {
            var trace = outbox.FindProperty(name)!;
            Assert.Equal(length, trace.GetMaxLength());
            Assert.False(trace.IsUnicode());
            Assert.True(trace.IsNullable);
        }
        Assert.Equal(OutboxMessage.OrderingKeyMaxLength, outbox.FindProperty(nameof(OutboxMessage.OrderingKey))!.GetMaxLength());
        Assert.True(outbox.FindProperty(nameof(OutboxMessage.OrderingKey))!.IsNullable);
        Assert.Collection(outbox.GetIndexes().OrderBy(index => index.Properties[0].Name, StringComparer.Ordinal),
            due =>
            {
                Assert.Equal([nameof(OutboxMessage.NextAttemptAt), nameof(OutboxMessage.OccurredAt)], due.Properties.Select(p => p.Name));
                Assert.Equal("[ProcessedAt] IS NULL AND [FailedAt] IS NULL", due.GetFilter());
            },
            ordered =>
            {
                Assert.Equal([nameof(OutboxMessage.OrderingKey), nameof(OutboxMessage.OccurredAt)], ordered.Properties.Select(p => p.Name));
                Assert.Equal("[ProcessedAt] IS NULL AND [FailedAt] IS NULL AND [OrderingKey] IS NOT NULL", ordered.GetFilter());
            });
    }

    [Fact]
    public void The_inbox_table_is_keyed_by_message_and_handler()
    {
        var inbox = Entity<InboxMessage>();

        Assert.Equal("InboxMessages", inbox.GetTableName());
        Assert.Equal([nameof(InboxMessage.MessageId), nameof(InboxMessage.Handler)], inbox.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.Equal(InboxMessage.HandlerMaxLength, inbox.FindProperty(nameof(InboxMessage.Handler))!.GetMaxLength());
    }
}
