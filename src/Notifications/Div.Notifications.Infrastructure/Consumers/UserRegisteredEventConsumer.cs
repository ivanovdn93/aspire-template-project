using Div.Notifications.Domain.Events;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Consumers;

public sealed class UserRegisteredEventConsumer(
    IOptions<KafkaSettings> kafkaSettings,
    INotificationService notificationService,
    ILogger<UserRegisteredEventConsumer> logger)
    : KafkaConsumerBase<UserRegisteredEvent>(kafkaSettings, logger)
{
    protected override Task HandleEventAsync(UserRegisteredEvent @event, CancellationToken cancellationToken)
        => notificationService.ProcessUserRegisteredEventAsync(@event, cancellationToken);
}
