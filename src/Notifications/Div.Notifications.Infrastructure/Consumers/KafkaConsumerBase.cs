using System.Text.Json;
using Confluent.Kafka;
using Div.Notifications.Domain.Interfaces;
using Div.Notifications.Infrastructure.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Notifications.Infrastructure.Consumers;

public abstract class KafkaConsumerBase<TEvent> : IEventConsumer, IDisposable
{
    private readonly IConsumer<string, string> _consumer;
    private readonly ILogger _logger;
    private readonly TimeSpan _errorBackoff = TimeSpan.FromSeconds(5);
    private string? _topic;
    private bool _disposed;

    protected KafkaConsumerBase(
        IOptions<KafkaSettings> kafkaSettings,
        ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(kafkaSettings);

        _logger = logger;
        var settings = kafkaSettings.Value;

        var groupId = string.IsNullOrWhiteSpace(settings.GroupId)
            ? $"{GetType().Name}-group"
            : settings.GroupId;

        var config = new ConsumerConfig
        {
            BootstrapServers = settings.BootstrapServers,
            GroupId = groupId,
            EnableAutoCommit = false,
            EnableAutoOffsetStore = false,
            AutoOffsetReset = AutoOffsetReset.Earliest
        };

        _consumer = new ConsumerBuilder<string, string>(config).Build();
    }

    public void Subscribe(string topic)
    {
        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Kafka topic is not configured", nameof(topic));
        }

        _topic = topic;
        _consumer.Subscribe(topic);
        _logger.LogInformation("Subscribed to topic {Topic}", topic);
    }

    public async Task ConsumeAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_topic))
        {
            throw new InvalidOperationException("Kafka consumer must subscribe to a topic before consuming.");
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var result = _consumer.Consume(cancellationToken);
                if (result?.Message?.Value is not { Length: > 0 } payload)
                {
                    continue;
                }

                var domainEvent = DeserializeEvent(payload);
                if (domainEvent == null)
                {
                    _logger.LogWarning("Skipping message from topic {Topic}: failed to deserialize payload", _topic);
                    _consumer.StoreOffset(result);
                    _consumer.Commit(result);
                    continue;
                }

                await HandleEventAsync(domainEvent, cancellationToken);

                _consumer.StoreOffset(result);
                _consumer.Commit(result);
            }
            catch (ConsumeException ex)
            {
                _logger.LogError(ex, "Error while consuming from topic {Topic}", _topic);
                await Task.Delay(_errorBackoff, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error while processing Kafka message from {Topic}", _topic);
                await Task.Delay(_errorBackoff, cancellationToken);
            }
        }
    }

    private static JsonSerializerOptions SerializerOptions => new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected abstract Task HandleEventAsync(TEvent @event, CancellationToken cancellationToken);

    private TEvent? DeserializeEvent(string payload)
    {
        try
        {
            return JsonSerializer.Deserialize<TEvent>(payload, SerializerOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to deserialize payload to {EventType}", typeof(TEvent).Name);
            return default;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _consumer.Close();
        _consumer.Dispose();
    }
}
