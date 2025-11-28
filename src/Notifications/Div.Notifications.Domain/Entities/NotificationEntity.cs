namespace Div.Notifications.Domain.Entities;

using System;

public class NotificationEntity(
    Guid? userId,
    string content,
    NotificationType type,
    string destination,
    DateTime createdAt,
    string? idempotencyKey = null)
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid? UserId { get; private set; } = userId;
    public string Content { get; private set; } = content;
    public NotificationType Type { get; private set; } = type;
    public NotificationStatus Status { get; private set; } = NotificationStatus.Pending;
    public DateTime CreatedAt { get; private set; } = createdAt;
    public int RetryCount { get; private set; } = 0;
    public DateTime? NextRetryAt { get; private set; }
    public string Destination { get; private set; } = destination;
    public string? IdempotencyKey { get; private set; } = idempotencyKey;
    public byte[] RowVersion { get; private set; } = [];

    public void MarkAsInProgress(DateTime now, TimeSpan lockDuration)
    {
        Status = NotificationStatus.InProgress;
        NextRetryAt = now.Add(lockDuration);
        CreatedAt = CreatedAt == default ? now : CreatedAt;
    }

    public void MarkAsSent()
    {
        Status = NotificationStatus.Sent;
        NextRetryAt = null;
    }
    
    public void MarkAsFailed(TimeSpan nextRetryDelay, DateTime now)
    {
        Status = NotificationStatus.Failed;
        RetryCount++;
        NextRetryAt = now.Add(nextRetryDelay);
    }

    public void MarkAsPermanentlyFailed()
    {
        Status = NotificationStatus.Failed;
        RetryCount++;
        NextRetryAt = null;
    }
}
