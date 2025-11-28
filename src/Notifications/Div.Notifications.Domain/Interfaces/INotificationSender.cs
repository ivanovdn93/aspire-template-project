using Div.Notifications.Domain.Entities;

namespace Div.Notifications.Domain.Interfaces;

public interface INotificationSender
{
    NotificationType Type { get; }
    Task<bool> SendAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
}