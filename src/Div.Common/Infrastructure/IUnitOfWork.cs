using System.Threading;
using System.Threading.Tasks;

namespace Div.Common.Infrastructure;

/// <summary>
/// Abstraction over transactional work with the database context.
/// </summary>
public interface IUnitOfWork
{
    /// <summary>
    /// Begins a new transaction if none exists.
    /// </summary>
    Task BeginTransactionIfNotExistAsync(CancellationToken ct = default);

    /// <summary>
    /// Persists pending changes and commits the active transaction.
    /// </summary>
    Task CommitAsync(CancellationToken ct = default);

    /// <summary>
    /// Rolls back the active transaction.
    /// </summary>
    Task RollbackAsync(CancellationToken ct = default);
}
