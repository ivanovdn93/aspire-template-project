namespace Div.Common.Models;

/// <summary>
/// Represents a message in the outbox awaiting processing and publication to Kafka.
/// Implements the Transactional Outbox pattern for reliable event publishing.
/// </summary>
public sealed class OutboxMessage
{
    public Guid Id { get; init; }

    public required string Topic { get; init; }

    /// <summary>
    /// Gets the Kafka partition key for message ordering within partitions.
    /// If null, a random partition will be used.
    /// Use entity ID or aggregate ID to ensure related events go to the same partition.
    /// </summary>
    public string? PartitionKey { get; init; }

    public required string MessageType { get; init; }

    public required string Payload { get; init; }

    public DateTime CreatedAt { get; init; }

    /// <summary>
    /// Idempotency key to prevent duplicate message processing.
    /// Should be unique per business event (e.g., "user-registered-{userId}", "appointment-{appointmentId}-cancelled").
    /// If null, no idempotency check is performed.
    /// </summary>
    public string? IdempotencyKey { get; init; }

    public DateTime? ProcessedAt { get; set; }

    public bool IsProcessed { get; set; }

    public string? LastError { get; set; }

    public int RetryCount { get; set; }

    public DateTime? NextRetryAt { get; set; }

    /// <summary>
    /// Maximum number of retry attempts before moving to dead letter queue.
    /// If null, uses default from ResilienceSettings.
    /// </summary>
    public int? MaxRetryCount { get; init; }

    /// <summary>
    /// Indicates which outbox processor locked this message for processing.
    /// Used to prevent duplicate deliveries when multiple instances work in parallel.
    /// </summary>
    public string? LockedBy { get; set; }

    /// <summary>
    /// Expiration time for the current lock.
    /// Messages become eligible again when the lock expires (e.g., worker crashed).
    /// </summary>
    public DateTime? LockedUntil { get; set; }
}
