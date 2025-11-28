using Div.Notifications.Domain.Events;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Consumers;

public sealed class UserResetPasswordStartedEventConsumer(
    IOptions<KafkaSettings> kafkaSettings,
    INotificationService notificationService,
    ILogger<UserResetPasswordStartedEventConsumer> logger)
    : KafkaConsumerBase<UserResetPasswordStartedEvent>(kafkaSettings, logger)
{
    protected override Task HandleEventAsync(UserResetPasswordStartedEvent @event, CancellationToken cancellationToken)
        => notificationService.ProcessUserResetPasswordStartedEventAsync(@event, cancellationToken);
}
