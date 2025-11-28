using Div.Common.Infrastructure;
using Div.Notifications.Application.Services;
using Div.Notifications.Application.Settings;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Events;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Div.TestSupport;

namespace Div.Notifications.Tests.UnitTests;

public sealed class NotificationServiceTests
{
    private readonly INotificationRepository _repository = Substitute.For<INotificationRepository>();
    private readonly ITelegramUserRepository _telegramUserRepository = Substitute.For<ITelegramUserRepository>();
    private readonly ILogger<NotificationService> _logger = Substitute.For<ILogger<NotificationService>>();
    private readonly TestDateTimeProvider _clock = new(new DateTimeOffset(2024, 11, 21, 12, 0, 0, TimeSpan.Zero));
    private readonly NotificationProcessingSettings _settings = new() { MaxRetryAttempts = 3 };
    private readonly DateTime _now = new(2024, 11, 21, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ProcessNotificationAsync_MarksNotificationSent_WhenSenderSucceeds()
    {
        var sender = Substitute.For<INotificationSender>();
        sender.Type.Returns(NotificationType.Email);
        sender.SendAsync(Arg.Any<NotificationEntity>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var service = CreateService([sender]);
        var notification = new NotificationEntity(
            Guid.NewGuid(),
            "hello",
            NotificationType.Email,
            "user@example.com",
            _now);

        await service.ProcessNotificationAsync(notification);

        notification.Status.Should().Be(NotificationStatus.Sent);
        notification.RetryCount.Should().Be(0);
        notification.NextRetryAt.Should().BeNull();
        await _repository.Received(1).UpdateAsync(
            Arg.Is<NotificationEntity>(n => n.Status == NotificationStatus.Sent),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessNotificationAsync_SchedulesRetry_WhenSenderFailsAndAttemptsRemain()
    {
        var sender = Substitute.For<INotificationSender>();
        sender.Type.Returns(NotificationType.Email);
        sender.SendAsync(Arg.Any<NotificationEntity>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        var service = CreateService([sender]);
        var notification = new NotificationEntity(
            Guid.NewGuid(),
            "retry-me",
            NotificationType.Email,
            "user@example.com",
            _now);

        await service.ProcessNotificationAsync(notification);

        notification.Status.Should().Be(NotificationStatus.Failed);
        notification.RetryCount.Should().Be(1);
        notification.NextRetryAt.Should().Be(_now.AddSeconds(5));
        await _repository.Received(1).UpdateAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Status == NotificationStatus.Failed &&
                n.RetryCount == 1 &&
                n.NextRetryAt == _now.AddSeconds(5)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessNotificationAsync_MarksPermanentlyFailed_WhenMaxRetriesReached()
    {
        var sender = Substitute.For<INotificationSender>();
        sender.Type.Returns(NotificationType.Email);
        sender.SendAsync(Arg.Any<NotificationEntity>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        var service = CreateService([sender]);
        var notification = new NotificationEntity(
            Guid.NewGuid(),
            "give up",
            NotificationType.Email,
            "user@example.com",
            _now);
        for (var i = 0; i < _settings.MaxRetryAttempts - 1; i++)
        {
            notification.MarkAsFailed(TimeSpan.Zero, _now);
        }

        await service.ProcessNotificationAsync(notification);

        notification.Status.Should().Be(NotificationStatus.Failed);
        notification.RetryCount.Should().Be(_settings.MaxRetryAttempts);
        notification.NextRetryAt.Should().BeNull();
        await _repository.Received(1).UpdateAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Status == NotificationStatus.Failed &&
                n.RetryCount == _settings.MaxRetryAttempts &&
                n.NextRetryAt == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessNotificationAsync_RetriesAfterException_FromSender()
    {
        var sender = Substitute.For<INotificationSender>();
        sender.Type.Returns(NotificationType.Email);
        sender.SendAsync(Arg.Any<NotificationEntity>(), Arg.Any<CancellationToken>())
            .Returns<Task<bool>>(_ => throw new InvalidOperationException("boom"));

        var service = CreateService([sender]);
        var notification = new NotificationEntity(
            Guid.NewGuid(),
            "will throw",
            NotificationType.Email,
            "user@example.com",
            _now);

        await service.ProcessNotificationAsync(notification);

        notification.Status.Should().Be(NotificationStatus.Failed);
        notification.RetryCount.Should().Be(1);
        notification.NextRetryAt.Should().Be(_now.AddSeconds(5));
        await _repository.Received(1).UpdateAsync(
            Arg.Is<NotificationEntity>(n => n.RetryCount == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessUserRegisteredEventAsync_AddsEmailAndTelegramNotifications()
    {
        var userId = Guid.NewGuid();
        _telegramUserRepository.GetTelegramChatIdAsync(userId, Arg.Any<CancellationToken>())
            .Returns(123456789L);

        var service = CreateService([]);

        var @event = new UserRegisteredEvent
        {
            UserId = userId.ToString(),
            Username = "tester",
            Email = "user@example.com"
        };

        await service.ProcessUserRegisteredEventAsync(@event);

        await _repository.Received(1).AddAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Type == NotificationType.Email &&
                n.Destination == "user@example.com" &&
                n.UserId == userId &&
                !string.IsNullOrWhiteSpace(n.IdempotencyKey) &&
                n.IdempotencyKey!.StartsWith("user-registered:email", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());

        await _repository.Received(1).AddAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Type == NotificationType.Telegram &&
                n.Destination == "123456789" &&
                n.UserId == userId &&
                !string.IsNullOrWhiteSpace(n.IdempotencyKey) &&
                n.IdempotencyKey!.StartsWith("user-registered:telegram", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessUserResetPasswordStartedEventAsync_AddsEmailNotification()
    {
        var service = CreateService([]);
        var request = new UserResetPasswordStartedEvent(
            "user@example.com",
            "https://reset/link");

        await service.ProcessUserResetPasswordStartedEventAsync(request);

        await _repository.Received(1).AddAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Type == NotificationType.Email &&
                n.Destination == "user@example.com" &&
                n.Content.Contains("https://reset/link", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessSendVerificationCodeAsync_AddsNotification()
    {
        var service = CreateService([]);
        var request = new UserSendEmailVerificationCodeEvent(
            "user@example.com",
            "123456");

        await service.ProcessSendVerificationCodeAsync(request);

        await _repository.Received(1).AddAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Type == NotificationType.Email &&
                n.Destination == "user@example.com" &&
                n.Content.Contains("123456", StringComparison.Ordinal)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessUserRegisteredEventAsync_Skips_WhenUserIdInvalid()
    {
        var service = CreateService([]);
        var @event = new UserRegisteredEvent
        {
            UserId = "invalid-guid",
            Username = "tester",
            Email = "user@example.com"
        };

        await service.ProcessUserRegisteredEventAsync(@event);

        await _repository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task ProcessNotificationAsync_MarksAsFailed_WhenSenderMissing()
    {
        var service = CreateService([]);
        var notification = new NotificationEntity(
            Guid.NewGuid(),
            "no-sender",
            NotificationType.Email,
            "user@example.com",
            _now);

        await service.ProcessNotificationAsync(notification);

        notification.Status.Should().Be(NotificationStatus.Failed);
        notification.RetryCount.Should().Be(1);
        notification.NextRetryAt.Should().BeNull();
        await _repository.Received(1).UpdateAsync(
            Arg.Is<NotificationEntity>(n =>
                n.Status == NotificationStatus.Failed &&
                n.RetryCount == 1 &&
                n.NextRetryAt == null),
            Arg.Any<CancellationToken>());
    }

    private NotificationService CreateService(IEnumerable<INotificationSender> senders)
    {
        return new NotificationService(
            _repository,
            senders,
            _logger,
            _telegramUserRepository,
            _clock,
            Options.Create(_settings));
    }
}
