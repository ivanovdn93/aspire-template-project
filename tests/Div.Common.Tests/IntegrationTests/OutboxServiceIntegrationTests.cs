using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Common.Services.DeadLetter;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Common.Tests.TestInfrastructure;
using FluentAssertions;
using Div.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.IntegrationTests;

public class OutboxServiceIntegrationTests : IDisposable
{
    private readonly TestDbContext _context;
    private readonly OutboxService<TestDbContext> _outboxService;
    private readonly TestDateTimeProvider _dateTimeProvider;

    public OutboxServiceIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new TestDbContext(options);
        _dateTimeProvider = new TestDateTimeProvider(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var resilienceOptions = Options.Create(new ResilienceSettings());
        var outboxOptions = Options.Create(new OutboxSettings());
        var deadLetterService = Substitute.For<IDeadLetterService>();

        _outboxService = new OutboxService<TestDbContext>(
            _context,
            _dateTimeProvider,
            resilienceOptions,
            outboxOptions,
            deadLetterService);
    }

    [Fact]
    public async Task AddMessageAsync_ShouldAddMessageToDatabase()
    {
        // Arrange
        var topic = "test.topic";
        var message = new { UserId = Guid.NewGuid(), Name = "Test User" };

        // Act
        var messageId = await _outboxService.AddMessageAsync(topic, message);

        // Assert
        messageId.Should().NotBeEmpty();
        var savedMessage = await _context.OutboxMessages.FindAsync(messageId);
        savedMessage.Should().NotBeNull();
        savedMessage!.Topic.Should().Be(topic);
        savedMessage.IsProcessed.Should().BeFalse();
    }

    [Fact]
    public async Task AddMessageAsync_WithIdempotencyKey_ShouldPreventDuplicates()
    {
        // Arrange
        var topic = "test.topic";
        var message = new { Data = "Test" };
        var idempotencyKey = "unique-key-123";

        // Act
        var messageId1 = await _outboxService.AddMessageAsync(topic, message, idempotencyKey);
        var messageId2 = await _outboxService.AddMessageAsync(topic, message, idempotencyKey);

        // Assert
        messageId1.Should().Be(messageId2);
        var count = await _context.OutboxMessages.CountAsync();
        count.Should().Be(1);
    }

    [Fact]
    public async Task GetPendingMessagesAsync_ShouldReturnUnprocessedMessages()
    {
        // Arrange
        await _outboxService.AddMessageAsync("topic1", new { Data = "Message 1" });
        await _outboxService.AddMessageAsync("topic2", new { Data = "Message 2" });
        await _outboxService.AddMessageAsync("topic3", new { Data = "Message 3" });

        // Act
        var pendingMessages = await _outboxService.GetPendingMessagesAsync(batchSize: 10);

        // Assert
        pendingMessages.Should().HaveCount(3);
        pendingMessages.Should().AllSatisfy(m => m.IsProcessed.Should().BeFalse());
    }

    [Fact]
    public async Task GetPendingMessagesAsync_ShouldRespectBatchSize()
    {
        // Arrange
        for (int i = 0; i < 5; i++)
        {
            await _outboxService.AddMessageAsync($"topic{i}", new { Data = $"Message {i}" });
        }

        // Act
        var pendingMessages = await _outboxService.GetPendingMessagesAsync(batchSize: 3);

        // Assert
        pendingMessages.Should().HaveCount(3);
    }

    [Fact]
    public async Task MarkAsProcessedAsync_ShouldUpdateMessageStatus()
    {
        // Arrange
        var messageId = await _outboxService.AddMessageAsync("test.topic", new { Data = "Test" });

        // Act
        await _outboxService.MarkAsProcessedAsync(messageId);

        // Assert
        var message = await _context.OutboxMessages.FindAsync(messageId);
        message.Should().NotBeNull();
        message!.IsProcessed.Should().BeTrue();
        message.ProcessedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task MarkAsFailedAsync_ShouldIncrementRetryCount()
    {
        // Arrange
        var messageId = await _outboxService.AddMessageAsync("test.topic", new { Data = "Test" });

        // Act
        await _outboxService.MarkAsFailedAsync(messageId, "Test error");

        // Assert
        var message = await _context.OutboxMessages.FindAsync(messageId);
        message.Should().NotBeNull();
        message!.RetryCount.Should().Be(1);
        message.LastError.Should().Be("Test error");
        message.NextRetryAt.Should().NotBeNull();
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
