using Div.Common.Infrastructure;

namespace Div.Files.Tests.TestInfrastructure;

internal sealed class NoopUnitOfWork : IUnitOfWork
{
    public Task BeginTransactionIfNotExistAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task CommitAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task RollbackAsync(CancellationToken ct = default) => Task.CompletedTask;
}
