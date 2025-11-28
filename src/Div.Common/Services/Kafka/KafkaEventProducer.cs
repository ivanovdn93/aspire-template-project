using Confluent.Kafka;
using Div.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Common.Services.Kafka;

public sealed class KafkaEventProducer : IEventProducer, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly ILogger<KafkaEventProducer> _logger;
    private bool _disposed;

    public KafkaEventProducer(
        IOptions<KafkaSettings> kafkaOptions,
        ILogger<KafkaEventProducer> logger)
    {
        ArgumentNullException.ThrowIfNull(kafkaOptions);
        ArgumentNullException.ThrowIfNull(logger);

        var settings = kafkaOptions.Value;
        var producerSettings = settings.Producer;

        var config = new ProducerConfig
        {
            BootstrapServers = settings.BootstrapServers,
            MessageTimeoutMs = producerSettings.MessageTimeoutMs,
            RequestTimeoutMs = producerSettings.RequestTimeoutMs,
            Acks = ParseAcks(producerSettings.Acks),
            EnableIdempotence = producerSettings.EnableIdempotence,
            MaxInFlight = producerSettings.MaxInFlight,
            CompressionType = ParseCompressionType(producerSettings.CompressionType),
            BatchSize = producerSettings.BatchSize,
            LingerMs = producerSettings.LingerMs
        };

        _producer = new ProducerBuilder<string, string>(config).Build();
        _logger = logger;
    }

    public Task ProduceAsync(string topic, string message, CancellationToken cancellationToken = default)
        => ProduceAsync(topic, message, key: null, cancellationToken);

    public async Task ProduceAsync(string topic, string message, string? key, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(topic);
        ArgumentNullException.ThrowIfNull(message);

        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Topic cannot be empty or whitespace.", nameof(topic));
        }

        try
        {
            var kafkaMessage = new Message<string, string>
            {
                Key = string.IsNullOrWhiteSpace(key) ? Guid.NewGuid().ToString("N") : key,
                Value = message
            };

            await _producer.ProduceAsync(topic, kafkaMessage, cancellationToken);
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, "Failed to send message to topic {Topic}: {Error}", topic, ex.Error.Reason);
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            _producer.Flush(TimeSpan.FromSeconds(2));
        }
        catch (ObjectDisposedException)
        {
            // Producer already disposed elsewhere.
        }

        _producer.Dispose();
    }

    private static Acks ParseAcks(string acks) => acks switch
    {
        "all" or "-1" => Acks.All,
        "1" => Acks.Leader,
        "0" => Acks.None,
        _ => Acks.All
    };

    private static CompressionType ParseCompressionType(string compressionType) => compressionType.ToLowerInvariant() switch
    {
        "none" => CompressionType.None,
        "gzip" => CompressionType.Gzip,
        "snappy" => CompressionType.Snappy,
        "lz4" => CompressionType.Lz4,
        "zstd" => CompressionType.Zstd,
        _ => CompressionType.Snappy
    };
}
