using Div.Common.Models;
using Microsoft.EntityFrameworkCore;

namespace Div.Common.Infrastructure;

/// <summary>
/// Defines a database context interface for outbox pattern implementation.
/// </summary>
public interface IOutboxDbContext
{
    DbSet<OutboxMessage> OutboxMessages { get; set; }

    DbSet<DeadLetterMessage> DeadLetterMessages { get; set; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}