using Confluent.Kafka;
using Div.Common.Services.Kafka;
using Div.Common.Settings;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Div.Common.Tests.UnitTests.Services;

public class KafkaEventProducerTests
{
    private readonly ILogger<KafkaEventProducer> _logger;
    private readonly KafkaSettings _kafkaSettings;

    public KafkaEventProducerTests()
    {
        _logger = Substitute.For<ILogger<KafkaEventProducer>>();

        _kafkaSettings = new KafkaSettings
        {
            BootstrapServers = "localhost:9092",
            Producer = new KafkaProducerSettings
            {
                MessageTimeoutMs = 5000,
                RequestTimeoutMs = 3000,
                Acks = "all",
                EnableIdempotence = true,
                MaxInFlight = 5,
                CompressionType = "snappy",
                BatchSize = 16384,
                LingerMs = 10
            }
        };
    }

    [Fact]
    public void Constructor_ShouldInitializeProducer()
    {
        // Act
        using var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Assert
        producer.Should().NotBeNull();
    }

    [Fact]
    public async Task ProduceAsync_WithNullTopic_ShouldThrowArgumentNullException()
    {
        // Arrange
        using var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Func<Task> act = async () => await producer.ProduceAsync(null!, "test message");

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ProduceAsync_WithNullMessage_ShouldThrowArgumentNullException()
    {
        // Arrange
        using var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Func<Task> act = async () => await producer.ProduceAsync("test.topic", null!);

        // Assert
        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ProduceAsync_WithEmptyTopic_ShouldThrowArgumentException()
    {
        // Arrange
        using var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Func<Task> act = async () => await producer.ProduceAsync("", "test message");

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Topic cannot be empty or whitespace.*");
    }

    [Fact]
    public async Task ProduceAsync_WithWhitespaceTopic_ShouldThrowArgumentException()
    {
        // Arrange
        using var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Func<Task> act = async () => await producer.ProduceAsync("   ", "test message");

        // Assert
        await act.Should().ThrowAsync<ArgumentException>()
            .WithMessage("Topic cannot be empty or whitespace.*");
    }

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        // Arrange
        var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Action act = () => producer.Dispose();

        // Assert
        act.Should().NotThrow();
    }

    [Fact]
    public void Dispose_CalledMultipleTimes_ShouldNotThrow()
    {
        // Arrange
        var producer = new KafkaEventProducer(
            Options.Create(_kafkaSettings),
            _logger);

        // Act
        Action act = () =>
        {
            producer.Dispose();
            producer.Dispose();
            producer.Dispose();
        };

        // Assert
        act.Should().NotThrow();
    }

    // Note: Full integration tests with actual Kafka will be in integration tests
    // These unit tests focus on validation and basic behavior
}
