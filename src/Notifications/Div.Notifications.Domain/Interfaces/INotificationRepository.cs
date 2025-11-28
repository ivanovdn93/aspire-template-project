using Div.Notifications.Domain.Entities;

namespace Div.Notifications.Domain.Interfaces;

using System;
using System.Collections.Generic;

public interface INotificationRepository
{
    Task AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
    Task UpdateAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
    Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<NotificationEntity>> GetPendingNotificationsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<NotificationEntity>> GetFailedNotificationsForRetryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationEntity>> GetReadyForProcessingAsync(
        int batchSize,
        DateTime currentUtc,
        CancellationToken cancellationToken = default);
}
