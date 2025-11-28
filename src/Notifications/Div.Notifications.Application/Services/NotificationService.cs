using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Events;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Domain.Repositories;
using Div.Common.Infrastructure;
using Div.Notifications.Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace Div.Notifications.Application.Services;

public sealed class NotificationService(
    INotificationRepository repository,
    IEnumerable<INotificationSender> senders,
    ILogger<NotificationService> logger,
    ITelegramUserRepository telegramUserRepository,
    IDateTimeProvider dateTimeProvider,
    IOptions<NotificationProcessingSettings> processingOptions)
    : INotificationService
{
    private readonly NotificationProcessingSettings _settings = processingOptions.Value;

    public async Task ProcessUserRegisteredEventAsync(UserRegisteredEvent @event, CancellationToken cancellationToken = default)
    {
        if (!Guid.TryParse(@event.UserId, out var userId))
        {
            logger.LogWarning("Skipping user registration event with invalid user id: {UserId}", @event.UserId);
            return;
        }

        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["Event"] = nameof(UserRegisteredEvent),
            ["UserId"] = userId,
            ["Email"] = @event.Email
        });

        logger.LogInformation("Processing user registration event");

        try
        {
            var notifications = new List<NotificationEntity>();
            var now = dateTimeProvider.UtcNow;

            notifications.Add(new NotificationEntity(
                userId,
                $"Welcome, {@event.Username}! Registration completed.",
                NotificationType.Email,
                @event.Email,
                now,
                BuildIdempotencyKey("user-registered:email", userId.ToString())));

            var telegramChatId = await telegramUserRepository.GetTelegramChatIdAsync(userId, cancellationToken);
            if (telegramChatId.HasValue)
            {
                notifications.Add(new NotificationEntity(
                    userId,
                    $"Welcome, {@event.Username}! You have successfully registered.",
                    NotificationType.Telegram,
                    telegramChatId.Value.ToString(),
                    now,
                    BuildIdempotencyKey("user-registered:telegram", userId.ToString())));
            }

            logger.LogDebug("Created {NotificationCount} notifications for registered user",
                notifications.Count);

            foreach (var notification in notifications)
            {
                await repository.AddAsync(notification, cancellationToken);
                logger.LogInformation("Notification {NotificationId} added to database",
                    notification.Id);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to process user registration event");
            throw;
        }
    }

    public async Task ProcessUserResetPasswordStartedEventAsync(UserResetPasswordStartedEvent @event, CancellationToken cancellationToken = default)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["Event"] = nameof(UserResetPasswordStartedEvent),
            ["Email"] = @event.Email
        });

        try
        {
            var notification = new NotificationEntity(
                null,
                $"Password reset link: {@event.ResetPasswordLink}.",
                NotificationType.Email,
                @event.Email,
                dateTimeProvider.UtcNow,
                BuildIdempotencyKey("reset-password", @event.Email, @event.ResetPasswordLink));
            
            await repository.AddAsync(notification, cancellationToken);
            logger.LogInformation("Notification {NotificationId} added to database for password reset",
                notification.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to queue reset password notification");
            throw;
        }
    }

    public async Task ProcessNotificationAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["NotificationId"] = notification.Id,
            ["UserId"] = notification.UserId,
            ["NotificationType"] = notification.Type,
            ["RetryCount"] = notification.RetryCount
        });

        logger.LogInformation("Processing notification via {NotificationType}", notification.Type);

        try
        {
            var sender = senders.FirstOrDefault(s => s.Type == notification.Type);
            if (sender == null)
            {
                logger.LogWarning("No sender found for notification type {NotificationType}", notification.Type);
                notification.MarkAsPermanentlyFailed();
                await repository.UpdateAsync(notification, cancellationToken);
                return;
            }

            var success = await sender.SendAsync(notification, cancellationToken);
            var now = dateTimeProvider.UtcNow;

            if (success)
            {
                notification.MarkAsSent();
                logger.LogInformation("Notification sent successfully");
            }
            else
            {
                var nextAttempt = notification.RetryCount + 1;
                var willRetry = nextAttempt < _settings.MaxRetryAttempts;
                if (willRetry)
                {
                    var delay = CalculateExponentialBackoff(notification.RetryCount);
                    notification.MarkAsFailed(delay, now);

                    logger.LogWarning("Failed to send notification. Retry {RetryAttempt} in {DelaySeconds}s",
                        nextAttempt, delay.TotalSeconds);
                }
                else
                {
                    notification.MarkAsPermanentlyFailed();
                    logger.LogError("Notification reached max retry attempts {MaxRetries}",
                        _settings.MaxRetryAttempts);
                }
            }

            await repository.UpdateAsync(notification, cancellationToken);
            logger.LogDebug("Notification {NotificationId} status updated to {Status}",
                notification.Id, notification.Status);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Concurrency conflict while updating notification {NotificationId}", notification.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error processing notification");
            
            var now = dateTimeProvider.UtcNow;
            var willRetry = notification.RetryCount + 1 < _settings.MaxRetryAttempts;
            if (willRetry)
            {
                var delay = CalculateExponentialBackoff(notification.RetryCount);
                notification.MarkAsFailed(delay, now);
            }
            else
            {
                notification.MarkAsPermanentlyFailed();
            }

            await repository.UpdateAsync(notification, cancellationToken);
        }
    }

    public async Task ProcessSendVerificationCodeAsync(UserSendEmailVerificationCodeEvent userSendEmailVerificationCodeEvent, CancellationToken cancellationToken = default)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["Event"] = nameof(UserSendEmailVerificationCodeEvent),
            ["Email"] = userSendEmailVerificationCodeEvent.Email
        });

        logger.LogInformation("Processing user send verification code request");

        try
        {
            var notifications = new List<NotificationEntity>
            {
                new NotificationEntity(
                null,
                $"Someone has created an account with this email address. " +
                $"If this was you, enter the verification code to confirm your email address. " +
                $"Your verification code: {userSendEmailVerificationCodeEvent.Code}. " +
                $"This code will expire within 15 minutes. " +
                $"If you didn't create this account, just ignore this message.",
                NotificationType.Email,
                userSendEmailVerificationCodeEvent.Email,
                dateTimeProvider.UtcNow,
                BuildIdempotencyKey("verify-email", userSendEmailVerificationCodeEvent.Email, userSendEmailVerificationCodeEvent.Code))
            };

            foreach (var notification in notifications)
            {
                await repository.AddAsync(notification, cancellationToken);
                logger.LogInformation("Notification {NotificationId} added to database for email verification",
                    notification.Id);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to process email verification notification");
            throw;
        }
    }

    private static TimeSpan CalculateExponentialBackoff(int retryCount)
    {
        const int maxDelayMinutes = 60;
        const int baseDelaySeconds = 5;
        
        var delaySeconds = Math.Min(
            baseDelaySeconds * Math.Pow(2, retryCount),
            maxDelayMinutes * 60
        );

        return TimeSpan.FromSeconds(delaySeconds);
    }
    
    private static string BuildIdempotencyKey(string prefix, params string[] parts)
    {
        var raw = string.Join(':', parts);
        var candidate = $"{prefix}:{raw}";

        if (candidate.Length <= 128)
        {
            return candidate;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
        return $"{prefix}:{hash}";
    }
}
