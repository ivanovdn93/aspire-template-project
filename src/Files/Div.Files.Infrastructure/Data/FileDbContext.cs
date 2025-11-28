using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Files.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Div.Files.Infrastructure.Data;

public sealed class FileDbContext(DbContextOptions<FileDbContext> options) : DbContext(options), IOutboxDbContext
{
    public DbSet<FileEntity> Files => Set<FileEntity>();

    // IOutboxDbContext implementation
    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<DeadLetterMessage> DeadLetterMessages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<FileEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.OriginalName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.StoredName).IsRequired().HasMaxLength(255);
            entity.Property(e => e.MimeType).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => e.SourceFileId);
            entity.HasIndex(e => new { e.UploadedBy, e.CreatedAt });
        });

        modelBuilder.Entity<DeadLetterMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.OriginalMessageId).IsRequired();
            entity.Property(e => e.Topic).IsRequired().HasMaxLength(255);
            entity.Property(e => e.MessageType).IsRequired().HasMaxLength(500);
            entity.Property(e => e.Payload).IsRequired();
            entity.Property(e => e.OriginalCreatedAt).IsRequired();
            entity.Property(e => e.MovedToDlqAt).IsRequired();
            entity.Property(e => e.TotalRetryCount).IsRequired();
            entity.Property(e => e.LastError).IsRequired();
            entity.Property(e => e.IsReprocessed).IsRequired();

            entity.HasIndex(e => e.OriginalMessageId);
            entity.HasIndex(e => e.MovedToDlqAt);
            entity.HasIndex(e => new { e.IsReprocessed, e.MovedToDlqAt });
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Topic).IsRequired().HasMaxLength(255);
            entity.Property(e => e.PartitionKey).HasMaxLength(255);
            entity.Property(e => e.MessageType).IsRequired().HasMaxLength(500);
            entity.Property(e => e.Payload).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.IdempotencyKey).HasMaxLength(255);
            entity.Property(e => e.LastError);
            entity.Property(e => e.LockedBy).HasMaxLength(255);
            entity.Property(e => e.LockedUntil);
            entity.Property(e => e.ProcessedAt);
            entity.Property(e => e.NextRetryAt);
            entity.Property(e => e.MaxRetryCount);

            entity.HasIndex(e => new { e.IsProcessed, e.NextRetryAt, e.CreatedAt })
                .HasDatabaseName("IX_OutboxMessages_Processing")
                .HasFilter("\"IsProcessed\" = false");

            entity.HasIndex(e => e.IdempotencyKey)
                .IsUnique()
                .HasDatabaseName("IX_OutboxMessages_IdempotencyKey")
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");

            entity.HasIndex(e => e.CreatedAt)
                .HasDatabaseName("IX_OutboxMessages_CreatedAt");

            entity.HasIndex(e => new { e.IsProcessed, e.ProcessedAt })
                .HasDatabaseName("IX_OutboxMessages_Processed")
                .HasFilter("\"IsProcessed\" = true");

            entity.HasIndex(e => e.Topic)
                .HasDatabaseName("IX_OutboxMessages_Topic");

            entity.HasIndex(e => e.PartitionKey)
                .HasDatabaseName("IX_OutboxMessages_PartitionKey")
                .HasFilter("\"PartitionKey\" IS NOT NULL");

            entity.HasIndex(e => e.LockedUntil)
                .HasDatabaseName("IX_OutboxMessages_Lock");
        });

        base.OnModelCreating(modelBuilder);
    }
}

public sealed class ApplicationContextFactory : IDesignTimeDbContextFactory<FileDbContext>
{
    public FileDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<FileDbContext>();
        var connectionString =
            Environment.GetEnvironmentVariable("FILES_DB_CONNECTION") ??
            Environment.GetEnvironmentVariable("ConnectionStrings__FilesDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string for FileDbContext not provided. Set FILES_DB_CONNECTION or ConnectionStrings__FilesDb.");
        }

        optionsBuilder.UseNpgsql(connectionString);

        return new FileDbContext(optionsBuilder.Options);
    }
}
