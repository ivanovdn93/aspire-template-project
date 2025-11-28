using Div.Notifications.Application.Services;
using Div.Notifications.Application.Settings;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Domain.Repositories;
using Div.Notifications.Infrastructure.Data;
using Div.Notifications.Infrastructure.Repositories;
using Div.Notifications.Tests.TestInfrastructure;
using FluentAssertions;
using Div.TestSupport;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Div.Notifications.Tests.IntegrationTests;

public sealed class NotificationServiceIntegrationTests
{
    private readonly DateTimeOffset _now = new(2024, 11, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ProcessNotificationAsync_ShouldPersistSentStatus()
    {
        await using var context = TestHelpers.CreateInMemoryContext();
        var dateProvider = new TestDateTimeProvider(_now);
        var repository = new NotificationRepository(context, dateProvider);
        var telegramRepo = new TelegramUserRepository(context);
        var sender = new TestNotificationSender(NotificationType.Email, true);

        var service = new NotificationService(
            repository,
            [sender],
            Substitute.For<ILogger<NotificationService>>(),
            telegramRepo,
            dateProvider,
            Options.Create(new NotificationProcessingSettings { MaxRetryAttempts = 3 }));

        var notification = new NotificationEntity(Guid.NewGuid(), "hi", NotificationType.Email, "user@example.com", _now.UtcDateTime);
        await repository.AddAsync(notification);

        await service.ProcessNotificationAsync(notification);

        var persisted = context.Notifications.Single(n => n.Id == notification.Id);
        persisted.Status.Should().Be(NotificationStatus.Sent);
        persisted.NextRetryAt.Should().BeNull();
        persisted.RetryCount.Should().Be(0);
    }

    [Fact]
    public async Task ProcessNotificationAsync_ShouldPersistRetryState_WhenSendingFails()
    {
        await using var context = TestHelpers.CreateInMemoryContext();
        var dateProvider = new TestDateTimeProvider(_now);
        var repository = new NotificationRepository(context, dateProvider);
        var telegramRepo = new TelegramUserRepository(context);
        var sender = new TestNotificationSender(NotificationType.Email, false);

        var service = new NotificationService(
            repository,
            [sender],
            Substitute.For<ILogger<NotificationService>>(),
            telegramRepo,
            dateProvider,
            Options.Create(new NotificationProcessingSettings { MaxRetryAttempts = 3 }));

        var notification = new NotificationEntity(Guid.NewGuid(), "retry", NotificationType.Email, "user@example.com", _now.UtcDateTime);
        await repository.AddAsync(notification);

        await service.ProcessNotificationAsync(notification);

        var persisted = context.Notifications.Single(n => n.Id == notification.Id);
        persisted.Status.Should().Be(NotificationStatus.Failed);
        persisted.RetryCount.Should().Be(1);
        persisted.NextRetryAt.Should().Be(_now.AddSeconds(5).UtcDateTime);
    }

    private sealed class TestNotificationSender : INotificationSender
    {
        private readonly bool _result;

        public TestNotificationSender(NotificationType type, bool result)
        {
            Type = type;
            _result = result;
        }

        public NotificationType Type { get; }

        public Task<bool> SendAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
            => Task.FromResult(_result);
    }
}
