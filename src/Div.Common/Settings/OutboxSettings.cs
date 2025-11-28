using System.ComponentModel.DataAnnotations;

namespace Div.Common.Settings;

/// <summary>
/// Configuration settings for the Outbox pattern implementation.
/// Controls polling intervals and batch processing for reliable message delivery.
/// </summary>
public sealed record OutboxSettings
{
    /// <summary>
    /// Interval in milliseconds between polling attempts for pending outbox messages.
    /// Lower values provide faster message delivery but increase database load.
    /// </summary>
    [Range(100, 60000, ErrorMessage = "PollingIntervalMs must be between 100ms and 60s")]
    public int PollingIntervalMs { get; init; } = 5000;

    /// <summary>
    /// Maximum number of messages to process in a single batch.
    /// Higher values improve throughput but increase memory usage.
    /// </summary>
    [Range(1, 1000, ErrorMessage = "BatchSize must be between 1 and 1000")]
    public int BatchSize { get; init; } = 10;

    /// <summary>
    /// How long (in seconds) a message is locked by a worker before it can be picked up again.
    /// Should be greater than expected processing time to avoid double delivery.
    /// </summary>
    [Range(5, 3600, ErrorMessage = "MessageLockTimeoutSeconds must be between 5 seconds and 1 hour")]
    public int MessageLockTimeoutSeconds { get; init; } = 60;

    /// <summary>
    /// Maximum age in hours before outbox messages are considered stale.
    /// Stale messages may be archived or cleaned up.
    /// </summary>
    [Range(1, 720, ErrorMessage = "MaxMessageAgeHours must be between 1 hour and 30 days")]
    public int MaxMessageAgeHours { get; init; } = 168; // 7 days

    /// <summary>
    /// Enable automatic cleanup of successfully processed messages older than MaxMessageAgeHours.
    /// </summary>
    public bool EnableAutoCleanup { get; init; } = false;
}
