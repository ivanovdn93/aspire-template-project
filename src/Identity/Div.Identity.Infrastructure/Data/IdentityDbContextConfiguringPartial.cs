using Div.Common.Infrastructure;
using Div.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Div.Identity.Infrastructure.Data;

public partial class IdentityDbContext : IOutboxDbContext
{
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<DeadLetterMessage> DeadLetterMessages { get; set; } = null!;

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("outbox_messages");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Topic)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(e => e.PartitionKey)
                .HasMaxLength(200);

            entity.Property(e => e.MessageType)
                .IsRequired()
                .HasMaxLength(500);

            entity.Property(e => e.Payload)
                .IsRequired();

            entity.Property(e => e.LastError)
                .HasMaxLength(2000);

            entity.Property(e => e.IdempotencyKey)
                .HasMaxLength(200);

            entity.Property(e => e.LockedBy)
                .HasMaxLength(200);

            entity.Property(e => e.LockedUntil);

            entity.HasIndex(e => new { e.IsProcessed, e.NextRetryAt })
                .HasDatabaseName("IX_OutboxMessages_ProcessingStatus");

            entity.HasIndex(e => e.CreatedAt)
                .HasDatabaseName("IX_OutboxMessages_CreatedAt");

            entity.HasIndex(e => e.Topic)
                .HasDatabaseName("IX_OutboxMessages_Topic");

            entity.HasIndex(e => e.PartitionKey)
                .HasDatabaseName("IX_OutboxMessages_PartitionKey");

            entity.HasIndex(e => e.IdempotencyKey)
                .HasDatabaseName("IX_OutboxMessages_IdempotencyKey")
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");

            entity.HasIndex(e => e.LockedUntil)
                .HasDatabaseName("IX_OutboxMessages_Lock");
        });

        modelBuilder.Entity<DeadLetterMessage>(entity =>
        {
            entity.ToTable("dead_letter_messages");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.OriginalMessageId)
                .IsRequired();

            entity.Property(e => e.Topic)
                .IsRequired()
                .HasMaxLength(255);

            entity.Property(e => e.MessageType)
                .IsRequired()
                .HasMaxLength(500);

            entity.Property(e => e.Payload)
                .IsRequired();

            entity.Property(e => e.LastError)
                .IsRequired();

            entity.Property(e => e.ErrorStackTrace)
                .HasMaxLength(4000);

            entity.Property(e => e.AdminNotes)
                .HasMaxLength(2000);

            entity.HasIndex(e => e.OriginalMessageId)
                .HasDatabaseName("IX_DeadLetterMessages_OriginalMessageId");

            entity.HasIndex(e => e.MovedToDlqAt)
                .HasDatabaseName("IX_DeadLetterMessages_MovedToDlqAt");

            entity.HasIndex(e => new { e.IsReprocessed, e.MovedToDlqAt })
                .HasDatabaseName("IX_DeadLetterMessages_ReprocessingStatus");
        });
    }
}
