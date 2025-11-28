using System.ComponentModel.DataAnnotations;

namespace Div.Common.Settings;

/// <summary>
/// Configuration settings for resilience patterns (retry, circuit breaker, timeout).
/// Used by Outbox pattern and Kafka integration for fault tolerance.
/// </summary>
public sealed record ResilienceSettings
{
    /// <summary>
    /// Maximum number of retry attempts for failed operations.
    /// </summary>
    [Range(1, 10)]
    public int MaxRetries { get; init; } = 5;

    /// <summary>
    /// Base delay in milliseconds for exponential backoff calculation.
    /// Actual delay = BaseRetryDelayMs * 2^retryCount
    /// </summary>
    [Range(100, 60000)]
    public int BaseRetryDelayMs { get; init; } = 1000;

    /// <summary>
    /// Circuit breaker failure threshold (percentage of failed requests before opening circuit).
    /// Value between 0.0 and 1.0 (e.g., 0.5 = 50% failure rate triggers circuit break).
    /// </summary>
    [Range(0.1, 1.0)]
    public double CircuitBreakerThreshold { get; init; } = 0.5;

    /// <summary>
    /// Duration in seconds to keep circuit breaker open before attempting recovery.
    /// </summary>
    [Range(5, 300)]
    public int CircuitBreakerDurationSeconds { get; init; } = 30;

    /// <summary>
    /// Timeout in milliseconds for individual operations.
    /// </summary>
    [Range(1000, 120000)]
    public int OperationTimeoutMs { get; init; } = 30000;

    /// <summary>
    /// Polling interval in milliseconds for OutboxProcessorService when no messages are pending.
    /// </summary>
    [Range(1000, 60000)]
    public int OutboxPollingIntervalMs { get; init; } = 5000;
}
