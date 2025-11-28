using Div.Notifications.Domain.Events;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Consumers;

public sealed class SendEmailVerificationEventConsumer(
    IOptions<KafkaSettings> kafkaSettings,
    INotificationService notificationService,
    ILogger<SendEmailVerificationEventConsumer> logger)
    : KafkaConsumerBase<UserSendEmailVerificationCodeEvent>(kafkaSettings, logger)
{
    protected override Task HandleEventAsync(UserSendEmailVerificationCodeEvent @event, CancellationToken cancellationToken)
        => notificationService.ProcessSendVerificationCodeAsync(@event, cancellationToken);
}
