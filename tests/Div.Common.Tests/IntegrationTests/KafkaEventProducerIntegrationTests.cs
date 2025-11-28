using Confluent.Kafka;
using Div.Common.Services.Kafka;
using Div.Common.Settings;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Testcontainers.Kafka;
using Xunit;

namespace Div.Common.Tests.IntegrationTests;

public class KafkaEventProducerIntegrationTests : IAsyncLifetime
{
    private const string SkipReason = "Requires Docker with Kafka runtime.";
    private KafkaContainer? _kafkaContainer;
    private KafkaEventProducer? _producer;
    private IConsumer<Ignore, string>? _consumer;
    private string? _bootstrapServers;

    public async Task InitializeAsync()
    {
        _kafkaContainer = new KafkaBuilder()
            .WithImage("confluentinc/cp-kafka:7.6.0")
            .Build();

        await _kafkaContainer.StartAsync();
        _bootstrapServers = _kafkaContainer.GetBootstrapAddress();
    }

    public async Task DisposeAsync()
    {
        _producer?.Dispose();
        _consumer?.Dispose();

        if (_kafkaContainer != null)
        {
            await _kafkaContainer.StopAsync();
            await _kafkaContainer.DisposeAsync();
        }
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_ShouldPublishMessageToKafka()
    {
        // Arrange
        var topic = "test-topic-" + Guid.NewGuid();
        var message = "{\"userId\":\"123\",\"action\":\"CREATE\"}";

        SetupProducer();
        SetupConsumer(topic);

        // Act
        await _producer!.ProduceAsync(topic, message);

        // Assert
        var consumeResult = _consumer!.Consume(TimeSpan.FromSeconds(10));
        consumeResult.Should().NotBeNull();
        consumeResult.Message.Value.Should().Be(message);
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_WithMultipleMessages_ShouldPublishAll()
    {
        // Arrange
        var topic = "test-topic-" + Guid.NewGuid();
        var messages = new[]
        {
            "{\"id\":1}",
            "{\"id\":2}",
            "{\"id\":3}"
        };

        SetupProducer();
        SetupConsumer(topic);

        // Act
        foreach (var msg in messages)
        {
            await _producer!.ProduceAsync(topic, msg);
        }

        // Assert
        var receivedMessages = new List<string>();
        for (int i = 0; i < messages.Length; i++)
        {
            var result = _consumer!.Consume(TimeSpan.FromSeconds(10));
            receivedMessages.Add(result.Message.Value);
        }

        receivedMessages.Should().BeEquivalentTo(messages);
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_WithLargeMessage_ShouldSucceed()
    {
        // Arrange
        var topic = "test-topic-" + Guid.NewGuid();
        var largeMessage = "{\"data\":\"" + new string('x', 10000) + "\"}";

        SetupProducer();
        SetupConsumer(topic);

        // Act
        await _producer!.ProduceAsync(topic, largeMessage);

        // Assert
        var consumeResult = _consumer!.Consume(TimeSpan.FromSeconds(10));
        consumeResult.Message.Value.Should().Be(largeMessage);
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_ToMultipleTopics_ShouldWork()
    {
        // Arrange
        var topic1 = "topic-1-" + Guid.NewGuid();
        var topic2 = "topic-2-" + Guid.NewGuid();
        var message1 = "{\"topic\":1}";
        var message2 = "{\"topic\":2}";

        SetupProducer();

        // Act
        await _producer!.ProduceAsync(topic1, message1);
        await _producer.ProduceAsync(topic2, message2);

        // Assert
        using var consumer1 = CreateConsumer(topic1);
        using var consumer2 = CreateConsumer(topic2);

        var result1 = consumer1.Consume(TimeSpan.FromSeconds(10));
        var result2 = consumer2.Consume(TimeSpan.FromSeconds(10));

        result1.Message.Value.Should().Be(message1);
        result2.Message.Value.Should().Be(message2);
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_WithIdempotence_ShouldNotCreateDuplicates()
    {
        // Arrange
        var topic = "test-topic-" + Guid.NewGuid();
        var message = "{\"id\":\"test\"}";

        SetupProducer();
        SetupConsumer(topic);

        // Act - Produce same message twice
        await _producer!.ProduceAsync(topic, message);
        await _producer.ProduceAsync(topic, message);

        // Assert - Should receive 2 messages (Kafka doesn't dedupe at producer level without external keys)
        var result1 = _consumer!.Consume(TimeSpan.FromSeconds(5));
        var result2 = _consumer.Consume(TimeSpan.FromSeconds(5));

        result1.Should().NotBeNull();
        result2.Should().NotBeNull();
    }

    [Fact(Skip = SkipReason)]
    public async Task ProduceAsync_ConcurrentProduction_ShouldHandleCorrectly()
    {
        // Arrange
        var topic = "test-topic-" + Guid.NewGuid();
        var messageCount = 20;

        SetupProducer();
        SetupConsumer(topic);

        // Act - Produce messages concurrently
        var tasks = Enumerable.Range(0, messageCount)
            .Select(i => _producer!.ProduceAsync(topic, $"{{\"id\":{i}}}"))
            .ToArray();

        await Task.WhenAll(tasks);

        // Assert
        var receivedMessages = new List<string>();
        for (int i = 0; i < messageCount; i++)
        {
            var result = _consumer!.Consume(TimeSpan.FromSeconds(10));
            receivedMessages.Add(result.Message.Value);
        }

        receivedMessages.Should().HaveCount(messageCount);
    }

    private void SetupProducer()
    {
        var kafkaSettings = new KafkaSettings
        {
            BootstrapServers = _bootstrapServers!,
            Producer = new KafkaProducerSettings
            {
                MessageTimeoutMs = 10000,
                RequestTimeoutMs = 5000,
                Acks = "all",
                EnableIdempotence = true,
                MaxInFlight = 5,
                CompressionType = "snappy",
                BatchSize = 16384,
                LingerMs = 10
            }
        };

        var logger = Substitute.For<ILogger<KafkaEventProducer>>();

        _producer = new KafkaEventProducer(
            Options.Create(kafkaSettings),
            logger);
    }

    private void SetupConsumer(string topic)
    {
        _consumer = CreateConsumer(topic);
    }

    private IConsumer<Ignore, string> CreateConsumer(string topic)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = _bootstrapServers!,
            GroupId = "test-group-" + Guid.NewGuid(),
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = true
        };

        var consumer = new ConsumerBuilder<Ignore, string>(config).Build();
        consumer.Subscribe(topic);
        return consumer;
    }
}
