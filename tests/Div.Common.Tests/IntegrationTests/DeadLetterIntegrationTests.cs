using Div.Common.Infrastructure;
using Div.Common.Services.DeadLetter;
using Div.Common.Services.Outbox;
using Div.Common.Settings;
using Div.Common.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Div.Common.Tests.IntegrationTests;

public class DeadLetterIntegrationTests : IDisposable
{
    private readonly TestDbContext _context;
    private readonly OutboxService<TestDbContext> _outboxService;
    private readonly DeadLetterService _deadLetterService;

    public DeadLetterIntegrationTests()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new TestDbContext(options);
        var dateTimeProvider = Substitute.For<IDateTimeProvider>();

        var timestamps = new Queue<DateTime>(new[]
        {
            new DateTime(2025, 01, 15, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2025, 01, 15, 10, 5, 0, DateTimeKind.Utc),
            new DateTime(2025, 01, 15, 10, 10, 0, DateTimeKind.Utc)
        });

        dateTimeProvider.UtcNow.Returns(_ =>
            timestamps.Count > 0 ? timestamps.Dequeue() : DateTime.UtcNow);

        var logger = Substitute.For<ILogger<DeadLetterService>>();

        var resilienceOptions = Options.Create(new ResilienceSettings());
        var outboxOptions = Options.Create(new OutboxSettings());
        _deadLetterService = new DeadLetterService(_context, dateTimeProvider, logger);

        _outboxService = new OutboxService<TestDbContext>(
            _context,
            dateTimeProvider,
            resilienceOptions,
            outboxOptions,
            _deadLetterService);
    }

    [Fact]
    public async Task MoveToDeadLetterAndReprocess_ShouldCreateNewOutboxMessage()
    {
        // Arrange
        var messageId = await _outboxService.AddMessageAsync("integration.topic", new { Id = 1 });
        var storedMessage = await _context.OutboxMessages.FindAsync(messageId);
        storedMessage!.RetryCount = 3;
        storedMessage.LastError = "Exceeded retries";
        await _context.SaveChangesAsync();

        // Act
        var dlqId = await _deadLetterService.MoveToDeadLetterQueueAsync(storedMessage);
        var newOutboxId = await _deadLetterService.ReprocessAsync(dlqId);

        // Assert
        dlqId.Should().NotBeEmpty();
        newOutboxId.Should().NotBe(messageId);

        var outboxMessages = await _context.OutboxMessages.OrderBy(m => m.CreatedAt).ToListAsync();
        outboxMessages.Should().HaveCount(2);
        outboxMessages.Last().IsProcessed.Should().BeFalse();

        var dlqMessage = await _context.DeadLetterMessages.FindAsync(dlqId);
        dlqMessage.Should().NotBeNull();
        dlqMessage!.IsReprocessed.Should().BeTrue();
        dlqMessage.ReprocessedAt.Should().NotBeNull();
        dlqMessage.OriginalMessageId.Should().Be(messageId);

        var newMessage = await _context.OutboxMessages.FindAsync(newOutboxId);
        newMessage.Should().NotBeNull();
        newMessage!.Payload.Should().Be(storedMessage.Payload);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}
