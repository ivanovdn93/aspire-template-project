using System.ComponentModel.DataAnnotations;

namespace Div.Common.Settings;

/// <summary>
/// Configuration for diagnostic telemetry (OpenTelemetry, health checks).
/// </summary>
public sealed record DiagnosticSettings
{
    /// <summary>
    /// Service name for telemetry (used in ActivitySource and Meter).
    /// </summary>
    [Required(ErrorMessage = "ServiceName is required for telemetry")]
    [MinLength(1, ErrorMessage = "ServiceName cannot be empty")]
    public string ServiceName { get; init; } = "Div.Common";

    /// <summary>
    /// Service version for telemetry.
    /// </summary>
    [Required]
    [MinLength(1)]
    public string ServiceVersion { get; init; } = "1.0.0";

    /// <summary>
    /// Enable distributed tracing (ActivitySource).
    /// </summary>
    public bool EnableTracing { get; init; } = true;

    /// <summary>
    /// Enable metrics collection (Meter).
    /// </summary>
    public bool EnableMetrics { get; init; } = true;

    /// <summary>
    /// Health check configuration.
    /// </summary>
    public HealthCheckSettings HealthChecks { get; init; } = new();
}

/// <summary>
/// Health check specific settings.
/// </summary>
public sealed record HealthCheckSettings
{
    /// <summary>
    /// Enable Outbox health check (monitors pending messages count).
    /// </summary>
    public bool EnableOutboxCheck { get; init; } = true;

    /// <summary>
    /// Enable Kafka health check (validates connectivity).
    /// </summary>
    public bool EnableKafkaCheck { get; init; } = true;

    /// <summary>
    /// Threshold for unhealthy Outbox (number of pending messages).
    /// Outbox is degraded if pending messages exceed this value.
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "OutboxUnhealthyThreshold must be greater than 0")]
    public int OutboxUnhealthyThreshold { get; init; } = 1000;

    /// <summary>
    /// Threshold for degraded Outbox (number of pending messages).
    /// </summary>
    [Range(1, int.MaxValue, ErrorMessage = "OutboxDegradedThreshold must be greater than 0")]
    public int OutboxDegradedThreshold { get; init; } = 100;

    /// <summary>
    /// Kafka health check timeout in milliseconds.
    /// </summary>
    [Range(100, 60000, ErrorMessage = "KafkaHealthCheckTimeoutMs must be between 100 and 60000")]
    public int KafkaHealthCheckTimeoutMs { get; init; } = 5000;
}
