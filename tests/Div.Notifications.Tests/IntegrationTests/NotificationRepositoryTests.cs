using Div.Common.Infrastructure;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Infrastructure.Data;
using Div.Notifications.Tests.TestInfrastructure;
using FluentAssertions;
using Div.TestSupport;
using Xunit;

namespace Div.Notifications.Tests.IntegrationTests;

public sealed class NotificationRepositoryTests
{
    [Fact]
    public async Task GetReadyForProcessingAsync_ShouldReturnDueNotificationsInOrder()
    {
        var now = new DateTime(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);
        var dateProvider = new TestDateTimeProvider(new DateTimeOffset(now));
        await using var context = TestHelpers.CreateInMemoryContext();
        var repository = new NotificationRepository(context, dateProvider);

        var pendingOld = new NotificationEntity(Guid.NewGuid(), "old", NotificationType.Email, "a@b.test", now.AddMinutes(-30));
        var pendingRecent = new NotificationEntity(Guid.NewGuid(), "recent", NotificationType.Telegram, "123", now.AddMinutes(-10));
        var failedDue = new NotificationEntity(Guid.NewGuid(), "retry", NotificationType.Email, "c@d.test", now.AddMinutes(-20));
        failedDue.MarkAsFailed(TimeSpan.Zero, now.AddMinutes(-5));

        var failedFuture = new NotificationEntity(Guid.NewGuid(), "future", NotificationType.Email, "x@y.test", now.AddMinutes(-15));
        failedFuture.MarkAsFailed(TimeSpan.FromMinutes(10), now);

        context.Notifications.AddRange(pendingOld, pendingRecent, failedDue, failedFuture);
        await context.SaveChangesAsync();

        var result = await repository.GetReadyForProcessingAsync(10, now);

        result.Should().HaveCount(3);
        result.Select(n => n.Id).Should().ContainInOrder(
            pendingOld.Id,
            pendingRecent.Id,
            failedDue.Id);
    }

    [Fact]
    public async Task GetFailedNotificationsForRetryAsync_ShouldReturnOnlyDueFailures()
    {
        var now = new DateTime(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);
        var dateProvider = new TestDateTimeProvider(new DateTimeOffset(now));
        await using var context = TestHelpers.CreateInMemoryContext();
        var repository = new NotificationRepository(context, dateProvider);

        var due = new NotificationEntity(Guid.NewGuid(), "due", NotificationType.Email, "a@b.test", now.AddMinutes(-1));
        due.MarkAsFailed(TimeSpan.Zero, now.AddMinutes(-1));

        var future = new NotificationEntity(Guid.NewGuid(), "future", NotificationType.Email, "c@d.test", now.AddMinutes(-2));
        future.MarkAsFailed(TimeSpan.FromMinutes(5), now);

        var pending = new NotificationEntity(Guid.NewGuid(), "pending", NotificationType.Telegram, "123", now);

        context.Notifications.AddRange(due, future, pending);
        await context.SaveChangesAsync();

        var result = await repository.GetFailedNotificationsForRetryAsync();

        result.Should().ContainSingle(n => n.Id == due.Id);
    }

    [Fact]
    public async Task AddAsync_ShouldSkipDuplicates_WhenIdempotencyKeyMatches()
    {
        var now = new DateTime(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);
        var dateProvider = new TestDateTimeProvider(new DateTimeOffset(now));
        await using var context = TestHelpers.CreateInMemoryContext();
        var repository = new NotificationRepository(context, dateProvider);

        var notification1 = new NotificationEntity(Guid.NewGuid(), "dup", NotificationType.Email, "a@b.test", now, "idem-1");
        var notification2 = new NotificationEntity(Guid.NewGuid(), "dup2", NotificationType.Email, "c@d.test", now, "idem-1");

        await repository.AddAsync(notification1);
        await repository.AddAsync(notification2);

        context.Notifications.Should().HaveCount(1);
        context.Notifications.Single().Content.Should().Be("dup");
    }

    [Fact]
    public async Task GetReadyForProcessingAsync_ShouldReclaimExpiredInProgressAndLockBatch()
    {
        var now = new DateTime(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);
        var dateProvider = new TestDateTimeProvider(new DateTimeOffset(now));
        await using var context = TestHelpers.CreateInMemoryContext();
        var repository = new NotificationRepository(context, dateProvider);

        var pending = new NotificationEntity(Guid.NewGuid(), "pending", NotificationType.Email, "a@b.test", now.AddMinutes(-30));
        var expiredInProgress = new NotificationEntity(Guid.NewGuid(), "stuck", NotificationType.Telegram, "123", now.AddMinutes(-20));
        expiredInProgress.MarkAsInProgress(now.AddMinutes(-10), TimeSpan.FromMinutes(1)); // lock expired

        var freshInProgress = new NotificationEntity(Guid.NewGuid(), "fresh", NotificationType.Email, "c@d.test", now.AddMinutes(-15));
        freshInProgress.MarkAsInProgress(now, TimeSpan.FromMinutes(10)); // lock not expired

        context.Notifications.AddRange(pending, expiredInProgress, freshInProgress);
        await context.SaveChangesAsync();

        var result = await repository.GetReadyForProcessingAsync(10, now);

        result.Should().HaveCount(2);
        result.Select(n => n.Id).Should().Contain(new[] { pending.Id, expiredInProgress.Id });

        foreach (var n in result)
        {
            n.Status.Should().Be(NotificationStatus.InProgress);
            n.NextRetryAt.Should().NotBeNull();
            n.NextRetryAt!.Value.Should().BeCloseTo(now.AddMinutes(2), TimeSpan.FromSeconds(5));
        }
    }
}
