using Div.Common.Infrastructure;
using Div.Common.Tests.TestInfrastructure;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.Infrastructure;

public class UnitOfWorkTests : IDisposable
{
    private readonly TestDbContext _dbContext;
    private readonly SqliteConnection _connection;
    private readonly ILogger<UnitOfWork> _logger;
    private readonly UnitOfWork _unitOfWork;

    public UnitOfWorkTests()
    {
        _connection = new SqliteConnection("Filename=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TestDbContext(options);
        _dbContext.Database.EnsureCreated();
        _logger = Substitute.For<ILogger<UnitOfWork>>();
        _unitOfWork = new UnitOfWork(_dbContext, _logger);
    }

    [Fact]
    public async Task BeginTransactionIfNotExistAsync_ShouldStartTransaction()
    {
        // Act
        await _unitOfWork.BeginTransactionIfNotExistAsync();

        // Assert
        _dbContext.Database.CurrentTransaction.Should().NotBeNull();
    }

    [Fact]
    public async Task BeginTransactionIfNotExistAsync_CalledTwice_ShouldReuseTransaction()
    {
        // Act
        await _unitOfWork.BeginTransactionIfNotExistAsync();
        var firstTransaction = _dbContext.Database.CurrentTransaction;

        await _unitOfWork.BeginTransactionIfNotExistAsync();
        var secondTransaction = _dbContext.Database.CurrentTransaction;

        // Assert
        firstTransaction.Should().NotBeNull();
        secondTransaction.Should().NotBeNull();
        firstTransaction!.TransactionId.Should().Be(secondTransaction!.TransactionId);
    }

    [Fact]
    public async Task CommitAsync_WithoutBeginTransaction_ShouldThrowInvalidOperationException()
    {
        // Act
        Func<Task> act = async () => await _unitOfWork.CommitAsync();

        // Assert
        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Cannot commit: no active transaction.*");
    }

    [Fact]
    public async Task CommitAsync_AfterBeginTransaction_ShouldCommitSuccessfully()
    {
        // Arrange
        await _unitOfWork.BeginTransactionIfNotExistAsync();
        var message = new Div.Common.Models.OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = "test.topic",
            MessageType = "TestEvent",
            Payload = "{}",
            CreatedAt = DateTime.UtcNow,
            IsProcessed = false,
            RetryCount = 0
        };
        _dbContext.OutboxMessages.Add(message);

        // Act
        await _unitOfWork.CommitAsync();

        // Assert
        var savedMessage = await _dbContext.OutboxMessages.FindAsync(message.Id);
        savedMessage.Should().NotBeNull();
        _dbContext.Database.CurrentTransaction.Should().BeNull();
    }

    [Fact]
    public async Task CommitAsync_OnException_ShouldRollbackAndRethrow()
    {
        // Arrange
        await _unitOfWork.BeginTransactionIfNotExistAsync();

        // Add invalid data that will cause SaveChanges to fail
        var invalidMessage = new Div.Common.Models.OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = null!, // Required field is null
            MessageType = "TestEvent",
            Payload = "{}",
            CreatedAt = DateTime.UtcNow,
            IsProcessed = false,
            RetryCount = 0
        };
        _dbContext.OutboxMessages.Add(invalidMessage);

        // Act
        Func<Task> act = async () => await _unitOfWork.CommitAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();

        // Transaction should be rolled back
        _dbContext.Database.CurrentTransaction.Should().BeNull();

        // No data should be saved
        var count = await _dbContext.OutboxMessages.CountAsync();
        count.Should().Be(0);
    }

    [Fact]
    public async Task Dispose_ShouldDisposeTransaction()
    {
        // Arrange
        await _unitOfWork.BeginTransactionIfNotExistAsync();

        // Act
        _unitOfWork.Dispose();

        // Assert
        _dbContext.Database.CurrentTransaction.Should().BeNull();
    }

    [Fact]
    public async Task Dispose_CalledMultipleTimes_ShouldNotThrow()
    {
        // Arrange
        await _unitOfWork.BeginTransactionIfNotExistAsync();

        // Act
        Action act = () =>
        {
            _unitOfWork.Dispose();
            _unitOfWork.Dispose();
            _unitOfWork.Dispose();
        };

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Dispose_WithoutTransaction_ShouldNotThrow()
    {
        // Act
        Action act = () => _unitOfWork.Dispose();

        // Assert
        act.Should().NotThrow();
    }

    public void Dispose()
    {
        _unitOfWork?.Dispose();
        _dbContext?.Database.EnsureDeleted();
        _dbContext?.Dispose();
        _connection?.Dispose();
    }
}
