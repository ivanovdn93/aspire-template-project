using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Events;

namespace Div.Notifications.Domain.Interfaces;

public interface INotificationService
{
    Task ProcessUserRegisteredEventAsync(UserRegisteredEvent @event, CancellationToken cancellationToken = default);
    Task ProcessUserResetPasswordStartedEventAsync(UserResetPasswordStartedEvent @event, CancellationToken cancellationToken = default);
    Task ProcessNotificationAsync(NotificationEntity notification, CancellationToken cancellationToken = default);
    Task ProcessSendVerificationCodeAsync(UserSendEmailVerificationCodeEvent userSendEmailVerificationCodeEvent, CancellationToken cancellationToken = default);
}
