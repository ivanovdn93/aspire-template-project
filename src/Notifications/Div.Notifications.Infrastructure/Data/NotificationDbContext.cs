using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Notifications.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Div.Notifications.Infrastructure.Data;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options), IOutboxDbContext
{
    public DbSet<NotificationEntity> Notifications => Set<NotificationEntity>();
    public DbSet<TelegramUserEntity> TelegramUsers => Set<TelegramUserEntity>();
    public DbSet<TelegramLinkingTokenEntity> TelegramLinkingTokens => Set<TelegramLinkingTokenEntity>();

    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<DeadLetterMessage> DeadLetterMessages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Content)
                .IsRequired()
                .HasMaxLength(2000);
            entity.Property(e => e.Type).IsRequired();
            entity.Property(e => e.Status).IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.Destination)
                .IsRequired()
                .HasMaxLength(512);
            entity.Property(e => e.UserId)
                .HasColumnType("uuid");
            entity.Property(e => e.RowVersion)
                .IsRowVersion();
            entity.Property(e => e.IdempotencyKey)
                .HasMaxLength(128);

            entity.HasIndex(e => new { e.Status, e.NextRetryAt });
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => e.UserId);
            entity.HasIndex(e => e.IdempotencyKey)
                .IsUnique()
                .HasFilter("\"IdempotencyKey\" IS NOT NULL");
        });

        modelBuilder.Entity<TelegramUserEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId)
                .HasColumnType("uuid")
                .IsRequired();
            entity.Property(e => e.TelegramChatId).IsRequired();
            entity.Property(e => e.LinkedAt).IsRequired();

            entity.HasIndex(e => e.UserId).IsUnique();
            entity.HasIndex(e => e.TelegramChatId).IsUnique();
        });

        modelBuilder.Entity<TelegramLinkingTokenEntity>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.UserId)
                .HasColumnType("uuid")
                .IsRequired();
            entity.Property(e => e.Token)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(e => e.CreatedAt).IsRequired();
            entity.Property(e => e.ExpiresAt).IsRequired();
            entity.Property(e => e.IsUsed).IsRequired();

            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasIndex(e => e.UserId);
        });

        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());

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

        base.OnModelCreating(modelBuilder);
    }
}

public sealed class ApplicationContextFactory : IDesignTimeDbContextFactory<NotificationDbContext>
{
    public NotificationDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<NotificationDbContext>();
        var connectionString =
            Environment.GetEnvironmentVariable("NOTIFICATIONS_DB_CONNECTION") ??
            Environment.GetEnvironmentVariable("ConnectionStrings__NotificationsDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string for NotificationDbContext not provided. Set NOTIFICATIONS_DB_CONNECTION or ConnectionStrings__NotificationsDb.");
        }

        optionsBuilder.UseNpgsql(connectionString);

        return new NotificationDbContext(optionsBuilder.Options);
    }
}
