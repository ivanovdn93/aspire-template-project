using Div.Common.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Div.Common.Infrastructure;

/// <summary>
/// Entity Framework configuration for OutboxMessage with optimized database indexes.
/// </summary>
public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    /// <summary>
    /// Configures the OutboxMessage entity with indexes for optimal query performance.
    /// </summary>
    /// <param name="builder">Entity type builder.</param>
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.Property(m => m.Topic)
               .IsRequired()
               .HasMaxLength(255);

        builder.Property(m => m.MessageType)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(m => m.Payload)
               .IsRequired();

        builder.Property(m => m.CreatedAt)
               .IsRequired();

        builder.Property(m => m.IsProcessed)
               .IsRequired();

        builder.Property(m => m.RetryCount)
               .IsRequired();

        // Composite index for GetPendingMessagesAsync query
        // WHERE !IsProcessed AND (NextRetryAt == null OR NextRetryAt <= now) ORDER BY CreatedAt
        builder.HasIndex(m => new { m.IsProcessed, m.NextRetryAt, m.CreatedAt })
               .HasDatabaseName("IX_OutboxMessages_Processing")
               .HasFilter("\"IsProcessed\" = FALSE"); // Only index unprocessed messages

        // Unique index for IdempotencyKey to prevent duplicate events
        builder.HasIndex(m => m.IdempotencyKey)
               .IsUnique()
               .HasDatabaseName("IX_OutboxMessages_IdempotencyKey")
               .HasFilter("\"IdempotencyKey\" IS NOT NULL"); // Partial index for non-null values

        // Index for cleanup operations and time-based queries
        builder.HasIndex(m => m.CreatedAt)
               .HasDatabaseName("IX_OutboxMessages_CreatedAt");

        // Index for ProcessedAt for analytics and cleanup of old processed messages
        builder.HasIndex(m => new { m.IsProcessed, m.ProcessedAt })
               .HasDatabaseName("IX_OutboxMessages_Processed")
               .HasFilter("\"IsProcessed\" = TRUE"); // Only index processed messages

        // Index for Topic to support filtering by topic (e.g., DLQ operations, analytics)
        builder.HasIndex(m => m.Topic)
               .HasDatabaseName("IX_OutboxMessages_Topic");

        // Index for PartitionKey to support partition-based queries
        builder.HasIndex(m => m.PartitionKey)
               .HasDatabaseName("IX_OutboxMessages_PartitionKey")
               .HasFilter("\"PartitionKey\" IS NOT NULL"); // Partial index for non-null values
    }
}
