using Div.Common.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Div.Files.Tests.TestInfrastructure;

/// <summary>
/// Lightweight UnitOfWork for in-memory tests: commits simply flush DbContext changes.
/// </summary>
internal sealed class InMemoryUnitOfWork<TContext>(TContext dbContext) : IUnitOfWork where TContext : DbContext
{
    public Task BeginTransactionIfNotExistAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task CommitAsync(CancellationToken ct = default) => dbContext.SaveChangesAsync(ct);

    public Task RollbackAsync(CancellationToken ct = default)
    {
        // For in-memory provider we cannot rollback, but we keep API parity.
        return Task.CompletedTask;
    }
}
