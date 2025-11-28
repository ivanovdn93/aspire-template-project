using Div.Notifications.Domain.Interfaces;
using Div.Common.Infrastructure;
using Div.Notifications.Application.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Worker.BackgroundServices;

public sealed class NotificationProcessingService(
    IServiceScopeFactory scopeFactory,
    ILogger<NotificationProcessingService> logger,
    IOptions<NotificationProcessingSettings> options,
    IDateTimeProvider dateTimeProvider)
    : BackgroundService
{
    private readonly NotificationProcessingSettings _settings = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Notification processing service started");
        
        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = await ProcessBatchAsync(stoppingToken);
            await Task.Delay(delay, stoppingToken);
        }
        
        logger.LogInformation("Notification processing service stopped");
    }

    private async Task<TimeSpan> ProcessBatchAsync(CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<INotificationRepository>();
        var service = scope.ServiceProvider.GetRequiredService<INotificationService>();
        using var batchScope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["BatchSize"] = _settings.BatchSize,
            ["IdleDelaySeconds"] = _settings.IdleDelaySeconds,
            ["ErrorDelaySeconds"] = _settings.ErrorDelaySeconds
        });

        try
        {
            var readyForProcessing = await repository.GetReadyForProcessingAsync(
                _settings.BatchSize,
                dateTimeProvider.UtcNow,
                stoppingToken);

            foreach (var notification in readyForProcessing)
            {
                using var notificationScope = logger.BeginScope(new Dictionary<string, object?>
                {
                    ["NotificationId"] = notification.Id,
                    ["UserId"] = notification.UserId,
                    ["NotificationType"] = notification.Type,
                    ["RetryCount"] = notification.RetryCount
                });

                logger.LogInformation("Processing notification attempt {RetryAttempt}",
                    notification.RetryCount + 1);
                await service.ProcessNotificationAsync(notification, stoppingToken);
            }

            logger.LogInformation("Processing cycle completed. Pending or failed processed: {Count}",
                readyForProcessing.Count);

            return readyForProcessing.Count == 0
                ? TimeSpan.FromSeconds(_settings.IdleDelaySeconds)
                : TimeSpan.FromSeconds(1);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict while claiming notifications for processing");
            return TimeSpan.FromSeconds(1);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error during notification processing cycle");
            return TimeSpan.FromSeconds(_settings.ErrorDelaySeconds);
        }
    }
}
