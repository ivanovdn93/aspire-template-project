using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Common.Services.DeadLetter;
using Div.Common.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Div.Common.Tests.UnitTests.Services;

public class DeadLetterServiceTests : IDisposable
{
    private readonly TestDbContext _context;
    private readonly DeadLetterService _service;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly DateTime _fixedTime = new(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    public DeadLetterServiceTests()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new TestDbContext(options);
        _dateTimeProvider = Substitute.For<IDateTimeProvider>();
        _dateTimeProvider.UtcNow.Returns(_fixedTime);
        var logger = Substitute.For<ILogger<DeadLetterService>>();

        _service = new DeadLetterService(_context, _dateTimeProvider, logger);
    }

    [Fact]
    public async Task MoveToDeadLetterQueueAsync_ShouldCreateDeadLetterMessage()
    {
        // Arrange
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = "test.topic",
            MessageType = "TestEvent",
            Payload = "{\"test\":\"data\"}",
            CreatedAt = _fixedTime.AddMinutes(-5),
            RetryCount = 3,
            LastError = "Test error"
        };

        // Act
        var dlqId = await _service.MoveToDeadLetterQueueAsync(outboxMessage);

        // Assert
        dlqId.Should().NotBeEmpty();
        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().NotBeNull();
        dlqMessage!.OriginalMessageId.Should().Be(outboxMessage.Id);
        dlqMessage.Topic.Should().Be(outboxMessage.Topic);
        dlqMessage.MessageType.Should().Be(outboxMessage.MessageType);
        dlqMessage.Payload.Should().Be(outboxMessage.Payload);
        dlqMessage.TotalRetryCount.Should().Be(3);
        dlqMessage.LastError.Should().Be("Test error");
        dlqMessage.MovedToDlqAt.Should().Be(_fixedTime);
        dlqMessage.IsReprocessed.Should().BeFalse();
    }

    [Fact]
    public async Task MoveToDeadLetterQueueAsync_WithException_ShouldCaptureStackTrace()
    {
        // Arrange
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = "test.topic",
            MessageType = "TestEvent",
            Payload = "{\"test\":\"data\"}",
            CreatedAt = _fixedTime,
            RetryCount = 5
        };

        var exception = new InvalidOperationException("Test exception");

        // Act
        var dlqId = await _service.MoveToDeadLetterQueueAsync(outboxMessage, exception);

        // Assert
        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().NotBeNull();
        dlqMessage!.LastError.Should().Be("Test exception");
        dlqMessage.ErrorStackTrace.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task MoveToDeadLetterQueueAsync_WithNullMessage_ShouldThrowArgumentNullException()
    {
        // Act
        Func<Task> act = async () => await _service.MoveToDeadLetterQueueAsync(null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task GetDeadLetterMessagesAsync_ShouldReturnAllMessages()
    {
        // Arrange
        await CreateDeadLetterMessage("topic1");
        await CreateDeadLetterMessage("topic2");
        await CreateDeadLetterMessage("topic3");

        // Act
        var messages = await _service.GetDeadLetterMessagesAsync();

        // Assert
        messages.Should().HaveCount(3);
    }

    [Fact]
    public async Task GetDeadLetterMessagesAsync_WithTopicFilter_ShouldReturnFilteredMessages()
    {
        // Arrange
        await CreateDeadLetterMessage("topic1");
        await CreateDeadLetterMessage("topic1");
        await CreateDeadLetterMessage("topic2");

        // Act
        var messages = await _service.GetDeadLetterMessagesAsync("topic1");

        // Assert
        messages.Should().HaveCount(2);
        messages.Should().AllSatisfy(m => m.Topic.Should().Be("topic1"));
    }

    [Fact]
    public async Task GetDeadLetterMessagesAsync_ShouldOrderByMovedToDlqAtDescending()
    {
        // Arrange
        var time1 = _fixedTime.AddHours(-3);
        var time2 = _fixedTime.AddHours(-2);
        var time3 = _fixedTime.AddHours(-1);

        _dateTimeProvider.UtcNow.Returns(time1);
        var id1 = await CreateDeadLetterMessage("topic1");

        _dateTimeProvider.UtcNow.Returns(time2);
        var id2 = await CreateDeadLetterMessage("topic1");

        _dateTimeProvider.UtcNow.Returns(time3);
        var id3 = await CreateDeadLetterMessage("topic1");

        // Act
        var messages = await _service.GetDeadLetterMessagesAsync();

        // Assert
        messages.Should().HaveCount(3);
        messages[0].Id.Should().Be(id3);
        messages[1].Id.Should().Be(id2);
        messages[2].Id.Should().Be(id1);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnMessage()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");

        // Act
        var message = await _service.GetByIdAsync(dlqId);

        // Assert
        message.Should().NotBeNull();
        message!.Id.Should().Be(dlqId);
    }

    [Fact]
    public async Task GetByIdAsync_WithNonExistentId_ShouldReturnNull()
    {
        // Act
        var message = await _service.GetByIdAsync(Guid.NewGuid());

        // Assert
        message.Should().BeNull();
    }

    [Fact]
    public async Task ReprocessAsync_ShouldCreateNewOutboxMessage()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");

        // Act
        var newOutboxId = await _service.ReprocessAsync(dlqId);

        // Assert
        newOutboxId.Should().NotBeEmpty();
        var outboxMessage = await _context.OutboxMessages.FindAsync(newOutboxId);
        outboxMessage.Should().NotBeNull();
        outboxMessage!.Topic.Should().Be("test.topic");
        outboxMessage.IsProcessed.Should().BeFalse();
        outboxMessage.RetryCount.Should().Be(0);
        outboxMessage.CreatedAt.Should().Be(_fixedTime);
    }

    [Fact]
    public async Task ReprocessAsync_ShouldMarkDlqMessageAsReprocessed()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");

        // Act
        await _service.ReprocessAsync(dlqId);

        // Assert
        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().NotBeNull();
        dlqMessage!.IsReprocessed.Should().BeTrue();
        dlqMessage.ReprocessedAt.Should().Be(_fixedTime);
    }

    [Fact]
    public async Task ReprocessAsync_WithNonExistentId_ShouldThrowInvalidOperationException()
    {
        // Act
        Func<Task> act = async () => await _service.ReprocessAsync(Guid.NewGuid());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Dead letter message with ID * not found.");
    }

    [Fact]
    public async Task ReprocessAsync_AlreadyReprocessed_ShouldStillCreateNewOutboxMessage()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");
        await _service.ReprocessAsync(dlqId);

        // Act - Reprocess again
        var newOutboxId = await _service.ReprocessAsync(dlqId);

        // Assert
        newOutboxId.Should().NotBeEmpty();
        var outboxCount = await _context.OutboxMessages.CountAsync();
        outboxCount.Should().Be(2); // Two outbox messages created
    }

    [Fact]
    public async Task AddAdminNotesAsync_ShouldUpdateNotes()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");
        var notes = "Investigated - caused by network timeout";

        // Act
        await _service.AddAdminNotesAsync(dlqId, notes);

        // Assert
        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().NotBeNull();
        dlqMessage!.AdminNotes.Should().Be(notes);
    }

    [Fact]
    public async Task AddAdminNotesAsync_WithNullNotes_ShouldThrowArgumentNullException()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");

        // Act
        Func<Task> act = async () => await _service.AddAdminNotesAsync(dlqId, null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task AddAdminNotesAsync_WithNonExistentId_ShouldThrowInvalidOperationException()
    {
        // Act
        Func<Task> act = async () => await _service.AddAdminNotesAsync(Guid.NewGuid(), "notes");

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task DeleteAsync_ShouldRemoveMessage()
    {
        // Arrange
        var dlqId = await CreateDeadLetterMessage("test.topic");

        // Act
        await _service.DeleteAsync(dlqId);

        // Assert
        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().BeNull();
    }

    [Fact]
    public async Task DeleteAsync_WithNonExistentId_ShouldThrowInvalidOperationException()
    {
        // Act
        Func<Task> act = async () => await _service.DeleteAsync(Guid.NewGuid());

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    private async Task<Guid> CreateDeadLetterMessage(string topic)
    {
        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = topic,
            MessageType = "TestEvent",
            Payload = "{\"data\":\"test\"}",
            CreatedAt = _fixedTime.AddMinutes(-10),
            RetryCount = 3,
            LastError = "Max retries exceeded"
        };

        return await _service.MoveToDeadLetterQueueAsync(outboxMessage);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
