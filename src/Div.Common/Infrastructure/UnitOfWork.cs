using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;

namespace Div.Common.Infrastructure;

public sealed class UnitOfWork : IUnitOfWork, IAsyncDisposable, IDisposable
{
    private readonly DbContext _dbContext;
    private readonly ILogger<UnitOfWork> _logger;
    private IDbContextTransaction? _transaction;
    private Guid? _transactionId;

    public UnitOfWork(DbContext dbContext, ILogger<UnitOfWork> logger)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private bool HasActiveTransaction => _transaction != null;

    public async Task BeginTransactionIfNotExistAsync(CancellationToken ct = default)
    {
        if (HasActiveTransaction)
        {
            return;
        }

        _transaction = await _dbContext.Database.BeginTransactionAsync(ct);
        _transactionId = _transaction.TransactionId;

        _logger.LogDebug("Started transaction {TransactionId}", _transactionId);
    }

    public async Task CommitAsync(CancellationToken ct = default)
    {
        EnsureTransactionExists();

        try
        {
            await _dbContext.SaveChangesAsync(ct);
            await _transaction!.CommitAsync(ct);

            _logger.LogInformation(
                "Transaction {TransactionId} committed successfully",
                _transactionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error while committing transaction {TransactionId}. Rolling back...",
                _transactionId);

            await SafeRollbackAsync(ct);
            throw;
        }
        finally
        {
            await CleanupTransactionAsync();
        }
    }

    public async Task RollbackAsync(CancellationToken ct = default)
    {
        if (!HasActiveTransaction)
        {
            return;
        }

        try
        {
            await _transaction!.RollbackAsync(ct);

            _logger.LogWarning(
                "Transaction {TransactionId} rolled back",
                _transactionId);
        }
        finally
        {
            await CleanupTransactionAsync();
        }
    }

    private void EnsureTransactionExists()
    {
        if (!HasActiveTransaction)
        {
            throw new InvalidOperationException(
                "Cannot commit: no active transaction. Call BeginTransactionIfNotExistAsync first.");
        }
    }

    private async Task SafeRollbackAsync(CancellationToken ct)
    {
        try
        {
            if (HasActiveTransaction)
            {
                await _transaction!.RollbackAsync(ct);
            }
        }
        catch (Exception rollbackEx)
        {
            _logger.LogError(
                rollbackEx,
                "Failed to rollback transaction {TransactionId}",
                _transactionId);
        }
    }

    private async Task CleanupTransactionAsync()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        _transactionId = null;
    }

    public void Dispose()
    {
        _transaction?.Dispose();
        _transaction = null;
        _transactionId = null;
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction != null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        _transactionId = null;
        GC.SuppressFinalize(this);
    }
}
