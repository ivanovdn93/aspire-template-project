using Div.Common.Infrastructure;
using Div.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Div.Common.Tests.TestInfrastructure;

/// <summary>
/// Test DbContext implementing IOutboxDbContext for testing Outbox, DeadLetter and related services.
/// </summary>
public class TestDbContext : DbContext, IOutboxDbContext
{
    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options)
    {
    }

    public DbSet<OutboxMessage> OutboxMessages { get; set; } = null!;
    public DbSet<DeadLetterMessage> DeadLetterMessages { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Topic).IsRequired();
            entity.Property(e => e.MessageType).IsRequired();
            entity.Property(e => e.Payload).IsRequired();
        });

        modelBuilder.Entity<DeadLetterMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
        });
    }
}
