using System.Data;
using Div.Common.Infrastructure;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Div.Notifications.Infrastructure.Data;

public sealed class NotificationRepository(NotificationDbContext context, IDateTimeProvider dateTimeProvider) : INotificationRepository
{
    private static readonly TimeSpan ProcessingLockDuration = TimeSpan.FromMinutes(2);

    public async Task AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(notification.IdempotencyKey))
        {
            var exists = await context.Notifications
                .AsNoTracking()
                .AnyAsync(n => n.IdempotencyKey == notification.IdempotencyKey, cancellationToken);

            if (exists)
            {
                return;
            }
        }

        await context.Notifications.AddAsync(notification, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
    {
        context.Notifications.Update(notification);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await context.Notifications.FindAsync([id], cancellationToken);

    public async Task<IEnumerable<NotificationEntity>> GetPendingNotificationsAsync(CancellationToken cancellationToken = default)
        => await context.Notifications
            .Where(n => n.Status == NotificationStatus.Pending)
            .ToListAsync(cancellationToken);

    public async Task<IEnumerable<NotificationEntity>> GetFailedNotificationsForRetryAsync(CancellationToken cancellationToken = default)
        => await context.Notifications
            .Where(n => n.Status == NotificationStatus.Failed &&
                        n.NextRetryAt <= dateTimeProvider.UtcNow)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<NotificationEntity>> GetReadyForProcessingAsync(
        int batchSize,
        DateTime currentUtc,
        CancellationToken cancellationToken = default)
    {
        var providerName = context.Database.ProviderName ?? string.Empty;
        var useTransaction = providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase)
                             || providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase);
        IDbContextTransaction? transaction = null;

        if (useTransaction)
        {
            try
            {
                transaction = await context.Database.BeginTransactionAsync(
                    IsolationLevel.ReadCommitted,
                    cancellationToken);
            }
            catch (InvalidOperationException)
            {
                transaction = null;
            }
        }

        var ready = await context.Notifications
            .Where(n =>
                (n.Status == NotificationStatus.Pending && (n.NextRetryAt == null || n.NextRetryAt <= currentUtc)) ||
                (n.Status == NotificationStatus.Failed && n.NextRetryAt != null && n.NextRetryAt <= currentUtc) ||
                (n.Status == NotificationStatus.InProgress && n.NextRetryAt != null && n.NextRetryAt <= currentUtc))
            .OrderBy(n => n.NextRetryAt ?? n.CreatedAt)
            .ThenBy(n => n.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        foreach (var notification in ready)
        {
            notification.MarkAsInProgress(currentUtc, ProcessingLockDuration);
        }

        await context.SaveChangesAsync(cancellationToken);

        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return ready;
    }
}
