using Div.Common.HealthChecks;
using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Common.Settings;
using Div.Common.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.HealthChecks;

public class OutboxHealthCheckTests : IDisposable
{
    private readonly TestDbContext _context;
    private readonly OutboxHealthCheck _healthCheck;
    private readonly DiagnosticSettings _settings;

    public OutboxHealthCheckTests()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new TestDbContext(options);

        _settings = new DiagnosticSettings
        {
            HealthChecks = new HealthCheckSettings
            {
                OutboxDegradedThreshold = 100,
                OutboxUnhealthyThreshold = 500,
                KafkaHealthCheckTimeoutMs = 5000
            }
        };

        var logger = Substitute.For<ILogger<OutboxHealthCheck>>();

        _healthCheck = new OutboxHealthCheck(
            _context,
            logger,
            Options.Create(_settings));
    }

    [Fact]
    public async Task CheckHealthAsync_WithNoPendingMessages_ShouldBeHealthy()
    {
        // Arrange
        await AddProcessedOutboxMessage();

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data.Should().ContainKey("pending_messages");
        result.Data["pending_messages"].Should().Be(0);
    }

    [Fact]
    public async Task CheckHealthAsync_WithFewPendingMessages_ShouldBeHealthy()
    {
        // Arrange
        await AddPendingOutboxMessages(50);

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Healthy);
        result.Data["pending_messages"].Should().Be(50);
    }

    [Fact]
    public async Task CheckHealthAsync_WithDegradedThreshold_ShouldBeDegraded()
    {
        // Arrange
        await AddPendingOutboxMessages(150); // Above degraded threshold (100)

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
        result.Description.Should().Contain("elevated pending messages");
        result.Data["pending_messages"].Should().Be(150);
    }

    [Fact]
    public async Task CheckHealthAsync_WithUnhealthyThreshold_ShouldBeUnhealthy()
    {
        // Arrange
        await AddPendingOutboxMessages(600); // Above unhealthy threshold (500)

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().Contain("Too many pending messages");
        result.Data["pending_messages"].Should().Be(600);
    }

    [Fact]
    public async Task CheckHealthAsync_ShouldIncludeDlqCount()
    {
        // Arrange
        await AddPendingOutboxMessages(10);
        await AddDeadLetterMessages(5);

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Data.Should().ContainKey("dlq_messages");
        result.Data["dlq_messages"].Should().Be(5);
    }

    [Fact]
    public async Task CheckHealthAsync_ShouldIncludeThresholds()
    {
        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Data.Should().ContainKey("degraded_threshold");
        result.Data.Should().ContainKey("unhealthy_threshold");
        result.Data["degraded_threshold"].Should().Be(100);
        result.Data["unhealthy_threshold"].Should().Be(500);
    }

    [Fact]
    public async Task CheckHealthAsync_ExactlyAtDegradedThreshold_ShouldBeDegraded()
    {
        // Arrange
        await AddPendingOutboxMessages(100); // Exactly at threshold

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Degraded);
    }

    [Fact]
    public async Task CheckHealthAsync_ExactlyAtUnhealthyThreshold_ShouldBeUnhealthy()
    {
        // Arrange
        await AddPendingOutboxMessages(500); // Exactly at threshold

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task CheckHealthAsync_WithReprocessedDlqMessages_ShouldNotCountThem()
    {
        // Arrange
        await AddDeadLetterMessages(3);
        await AddReprocessedDeadLetterMessages(2);

        // Act
        var result = await _healthCheck.CheckHealthAsync(new HealthCheckContext());

        // Assert
        result.Data["dlq_messages"].Should().Be(3); // Only non-reprocessed
    }

    private async Task AddPendingOutboxMessages(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _context.OutboxMessages.Add(new OutboxMessage
            {
                Id = Guid.NewGuid(),
                Topic = $"test.topic.{i}",
                MessageType = "TestEvent",
                Payload = "{}",
                CreatedAt = DateTime.UtcNow,
                IsProcessed = false,
                ProcessedAt = null,
                RetryCount = 0
            });
        }
        await _context.SaveChangesAsync();
    }

    private async Task AddProcessedOutboxMessage()
    {
        _context.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = "test.topic",
            MessageType = "TestEvent",
            Payload = "{}",
            CreatedAt = DateTime.UtcNow,
            IsProcessed = true,
            ProcessedAt = DateTime.UtcNow,
            RetryCount = 0
        });
        await _context.SaveChangesAsync();
    }

    private async Task AddDeadLetterMessages(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _context.DeadLetterMessages.Add(new DeadLetterMessage
            {
                Id = Guid.NewGuid(),
                OriginalMessageId = Guid.NewGuid(),
                Topic = $"test.topic.{i}",
                MessageType = "TestEvent",
                Payload = "{}",
                OriginalCreatedAt = DateTime.UtcNow,
                MovedToDlqAt = DateTime.UtcNow,
                TotalRetryCount = 3,
                LastError = "Max retries exceeded",
                IsReprocessed = false
            });
        }
        await _context.SaveChangesAsync();
    }

    private async Task AddReprocessedDeadLetterMessages(int count)
    {
        for (int i = 0; i < count; i++)
        {
            _context.DeadLetterMessages.Add(new DeadLetterMessage
            {
                Id = Guid.NewGuid(),
                OriginalMessageId = Guid.NewGuid(),
                Topic = $"test.topic.{i}",
                MessageType = "TestEvent",
                Payload = "{}",
                OriginalCreatedAt = DateTime.UtcNow,
                MovedToDlqAt = DateTime.UtcNow,
                TotalRetryCount = 3,
                LastError = "Max retries exceeded",
                IsReprocessed = true,
                ReprocessedAt = DateTime.UtcNow
            });
        }
        await _context.SaveChangesAsync();
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
