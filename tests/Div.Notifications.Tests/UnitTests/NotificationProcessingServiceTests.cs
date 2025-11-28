using Div.Common.Infrastructure;
using Div.Notifications.Application.Settings;
using Div.Notifications.Domain.Entities;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Domain.Events;
using Div.Notifications.Worker.BackgroundServices;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Div.TestSupport;
using Xunit;

namespace Div.Notifications.Tests.UnitTests;

public sealed class NotificationProcessingServiceTests
{
    [Fact]
    public async Task ExecuteAsync_ProcessesReadyNotifications()
    {
        var clock = new TestDateTimeProvider(new DateTimeOffset(2024, 11, 21, 12, 0, 0, TimeSpan.Zero));

        var notification = new NotificationEntity(Guid.NewGuid(), "msg", NotificationType.Email, "user@example.com", clock.UtcNow);

        var repo = new FakeNotificationRepository([notification]);
        var service = new FakeNotificationService();

        using var provider = BuildProvider(repo, service, clock);
        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        var logger = provider.GetRequiredService<ILogger<NotificationProcessingService>>();

        var settings = Options.Create(new NotificationProcessingSettings
        {
            BatchSize = 10,
            IdleDelaySeconds = 0,
            ErrorDelaySeconds = 0,
            MaxRetryAttempts = 3
        });

        var processor = new NotificationProcessingService(scopeFactory, logger, settings, clock);

        await BackgroundServiceTestHost.RunUntilAsync(processor, () => service.Processed.Count == 1);

        service.Processed.Should().ContainSingle(x => x == notification.Id);
        repo.Requests.Should().BeGreaterThan(0);
    }

    private static ServiceProvider BuildProvider(INotificationRepository repo, INotificationService service, IDateTimeProvider dateProvider)
    {
        var services = new ServiceCollection();
        services.AddSingleton(repo);
        services.AddSingleton(service);
        services.AddSingleton(dateProvider);
        services.AddLogging();
        return services.BuildServiceProvider();
    }

    private sealed class FakeNotificationRepository : INotificationRepository
    {
        private readonly Queue<IReadOnlyList<NotificationEntity>> _batches;
        public int Requests { get; private set; }

        public FakeNotificationRepository(IEnumerable<NotificationEntity> batch)
        {
            _batches = new Queue<IReadOnlyList<NotificationEntity>>();
            _batches.Enqueue(batch.ToList());
            _batches.Enqueue(Array.Empty<NotificationEntity>()); // subsequent calls empty
        }

        public Task AddAsync(NotificationEntity notification, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task UpdateAsync(NotificationEntity notification, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<NotificationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<NotificationEntity?>(null);
        public Task<IEnumerable<NotificationEntity>> GetPendingNotificationsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IEnumerable<NotificationEntity>>(Array.Empty<NotificationEntity>());
        public Task<IEnumerable<NotificationEntity>> GetFailedNotificationsForRetryAsync(CancellationToken cancellationToken = default) => Task.FromResult<IEnumerable<NotificationEntity>>(Array.Empty<NotificationEntity>());

        public Task<IReadOnlyList<NotificationEntity>> GetReadyForProcessingAsync(int batchSize, DateTime currentUtc, CancellationToken cancellationToken = default)
        {
            Requests++;
            if (_batches.Count == 0)
            {
                return Task.FromResult<IReadOnlyList<NotificationEntity>>(Array.Empty<NotificationEntity>());
            }

            return Task.FromResult(_batches.Dequeue());
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<Guid> Processed { get; } = [];

        public Task ProcessNotificationAsync(NotificationEntity notification, CancellationToken cancellationToken = default)
        {
            Processed.Add(notification.Id);
            return Task.CompletedTask;
        }

        public Task ProcessUserRegisteredEventAsync(UserRegisteredEvent @event, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ProcessUserResetPasswordStartedEventAsync(UserResetPasswordStartedEvent @event, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ProcessSendVerificationCodeAsync(UserSendEmailVerificationCodeEvent userSendEmailVerificationCodeEvent, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
