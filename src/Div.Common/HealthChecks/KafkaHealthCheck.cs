using Confluent.Kafka;
using Div.Common.Settings;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Div.Common.HealthChecks;

/// <summary>
/// Health check for Kafka connectivity.
/// Validates connection to Kafka brokers by retrieving cluster metadata.
/// - Healthy: Successfully retrieved metadata from Kafka cluster
/// - Unhealthy: Cannot connect to Kafka or metadata retrieval failed
/// </summary>
public class KafkaHealthCheck : IHealthCheck
{
    private readonly ILogger<KafkaHealthCheck> _logger;
    private readonly KafkaSettings _kafkaSettings;
    private readonly DiagnosticSettings _diagnosticSettings;
    private readonly IKafkaMetadataProvider _metadataProvider;

    public KafkaHealthCheck(
        ILogger<KafkaHealthCheck> logger,
        IOptions<KafkaSettings> kafkaSettings,
        IOptions<DiagnosticSettings> diagnosticSettings,
        IKafkaMetadataProvider? metadataProvider = null,
        IKafkaAdminClientFactory? adminClientFactory = null)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _kafkaSettings = kafkaSettings.Value ?? throw new ArgumentNullException(nameof(kafkaSettings));
        _diagnosticSettings = diagnosticSettings.Value ?? throw new ArgumentNullException(nameof(diagnosticSettings));
        var factory = adminClientFactory ?? KafkaAdminClientFactory.Instance;
        _metadataProvider = metadataProvider ?? new KafkaMetadataProvider(factory);
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = new AdminClientConfig
            {
                BootstrapServers = _kafkaSettings.BootstrapServers,
                SocketTimeoutMs = _diagnosticSettings.HealthChecks.KafkaHealthCheckTimeoutMs
            };

            var metadata = _metadataProvider.GetMetadata(
                config,
                _diagnosticSettings.HealthChecks.KafkaHealthCheckTimeoutMs);

            if (metadata.BrokerCount == 0)
            {
                _logger.LogError("Kafka metadata retrieval failed: no brokers found");
                return Task.FromResult(HealthCheckResult.Unhealthy(
                    "Kafka cluster has no brokers available"));
            }

            var data = new Dictionary<string, object>
            {
                { "broker_count", metadata.BrokerCount },
                { "topic_count", metadata.TopicCount },
                { "brokers", string.Join(", ", metadata.Brokers) }
            };

            _logger.LogDebug(
                "Kafka health check succeeded: {BrokerCount} brokers, {TopicCount} topics",
                metadata.BrokerCount,
                metadata.TopicCount);

            return Task.FromResult(HealthCheckResult.Healthy(
                $"Kafka cluster is healthy: {metadata.BrokerCount} brokers connected",
                data: data));
        }
        catch (KafkaException ex)
        {
            _logger.LogError(ex, "Kafka health check failed with KafkaException");

            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Failed to connect to Kafka: {ex.Error.Reason}",
                exception: ex));
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Kafka health check timed out");

            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Kafka health check timed out after {_diagnosticSettings.HealthChecks.KafkaHealthCheckTimeoutMs}ms"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kafka health check failed with unexpected error");

            return Task.FromResult(HealthCheckResult.Unhealthy(
                "Failed to check Kafka connectivity",
                exception: ex));
        }
    }
}
