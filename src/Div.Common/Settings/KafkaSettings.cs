using System.ComponentModel.DataAnnotations;

using System.Diagnostics.CodeAnalysis;

namespace Div.Common.Settings;

/// <summary>
/// Common Kafka configuration shared by both producer and consumer.
/// </summary>
public sealed record KafkaSettings
{
    /// <summary>
    /// Kafka broker addresses in format "host1:port1,host2:port2".
    /// </summary>
    [Required(ErrorMessage = "Kafka BootstrapServers is required")]
    [MinLength(3, ErrorMessage = "BootstrapServers must contain valid broker addresses")]
    public required string BootstrapServers { get; init; }

    /// <summary>
    /// Topic names configuration for all domain events.
    /// </summary>
    [Required]
    [ValidateObjectMembers]
    public KafkaTopics Topics { get; init; } = new();

    /// <summary>
    /// Producer-specific configuration.
    /// </summary>
    [Required]
    [ValidateObjectMembers]
    public KafkaProducerSettings Producer { get; init; } = new();

    /// <summary>
    /// Consumer-specific configuration.
    /// </summary>
    [Required]
    [ValidateObjectMembers]
    public KafkaConsumerSettings Consumer { get; init; } = new();
}

/// <summary>
/// Kafka producer-specific configuration.
/// </summary>
public sealed record KafkaProducerSettings
{
    /// <summary>
    /// Maximum time allowed for message delivery (including retries).
    /// </summary>
    [Range(1000, 300000, ErrorMessage = "MessageTimeoutMs must be between 1s and 5min")]
    public int MessageTimeoutMs { get; init; } = 30000;

    /// <summary>
    /// Maximum time for individual broker requests.
    /// </summary>
    [Range(1000, 120000, ErrorMessage = "RequestTimeoutMs must be between 1s and 2min")]
    public int RequestTimeoutMs { get; init; } = 30000;

    /// <summary>
    /// Number of acknowledgments producer requires from brokers.
    /// -1/all = all replicas, 1 = leader only, 0 = no acknowledgment.
    /// </summary>
    [RegularExpression("^(all|-1|0|1)$", ErrorMessage = "Acks must be 'all', '-1', '0', or '1'")]
    public string Acks { get; init; } = "all";

    /// <summary>
    /// Enable idempotent producer to prevent duplicate messages.
    /// </summary>
    public bool EnableIdempotence { get; init; } = true;

    /// <summary>
    /// Maximum number of in-flight requests per connection.
    /// Must be <= 5 when EnableIdempotence = true.
    /// </summary>
    [Range(1, 5, ErrorMessage = "MaxInFlight must be between 1 and 5")]
    public int MaxInFlight { get; init; } = 5;

    /// <summary>
    /// Compression type for produced messages.
    /// </summary>
    [RegularExpression("^(none|gzip|snappy|lz4|zstd)$", ErrorMessage = "CompressionType must be none, gzip, snappy, lz4, or zstd")]
    public string CompressionType { get; init; } = "snappy";

    /// <summary>
    /// Batch size in bytes for producer batching optimization.
    /// </summary>
    [Range(0, 1048576, ErrorMessage = "BatchSize must be between 0 and 1MB")]
    public int BatchSize { get; init; } = 16384;

    /// <summary>
    /// Time to wait before sending batch if BatchSize not reached.
    /// </summary>
    [Range(0, 10000, ErrorMessage = "LingerMs must be between 0 and 10s")]
    public int LingerMs { get; init; } = 5;
}

/// <summary>
/// Kafka consumer-specific configuration.
/// </summary>
public sealed record KafkaConsumerSettings
{
    /// <summary>
    /// Consumer group identifier for coordinated consumption.
    /// </summary>
    [Required(ErrorMessage = "Consumer GroupId is required")]
    [MinLength(1, ErrorMessage = "GroupId cannot be empty")]
    public string GroupId { get; init; } = string.Empty;

    /// <summary>
    /// Behavior when no initial offset exists: earliest, latest, or error.
    /// </summary>
    [RegularExpression("^(earliest|latest|error)$", ErrorMessage = "AutoOffsetReset must be earliest, latest, or error")]
    public string AutoOffsetReset { get; init; } = "earliest";

    /// <summary>
    /// Enable automatic offset commit.
    /// </summary>
    public bool EnableAutoCommit { get; init; } = false;

    /// <summary>
    /// Auto-commit interval in milliseconds (when EnableAutoCommit = true).
    /// </summary>
    [Range(100, 60000, ErrorMessage = "AutoCommitIntervalMs must be between 100ms and 60s")]
    public int AutoCommitIntervalMs { get; init; } = 5000;

    /// <summary>
    /// Session timeout for consumer heartbeat detection.
    /// </summary>
    [Range(6000, 300000, ErrorMessage = "SessionTimeoutMs must be between 6s and 5min")]
    public int SessionTimeoutMs { get; init; } = 30000;

    /// <summary>
    /// Maximum time consumer can be idle before being considered failed.
    /// </summary>
    [Range(30000, 600000, ErrorMessage = "MaxPollIntervalMs must be between 30s and 10min")]
    public int MaxPollIntervalMs { get; init; } = 300000;

    /// <summary>
    /// Maximum number of messages to fetch in single poll.
    /// </summary>
    [Range(1, 10000, ErrorMessage = "MaxPollRecords must be between 1 and 10000")]
    public int MaxPollRecords { get; init; } = 500;

    /// <summary>
    /// Minimum bytes to fetch per request.
    /// </summary>
    [Range(1, 10485760, ErrorMessage = "FetchMinBytes must be between 1 byte and 10MB")]
    public int FetchMinBytes { get; init; } = 1;

    /// <summary>
    /// Maximum wait time for FetchMinBytes to accumulate.
    /// </summary>
    [Range(0, 60000, ErrorMessage = "FetchWaitMaxMs must be between 0 and 60s")]
    public int FetchWaitMaxMs { get; init; } = 500;
}

/// <summary>
/// Kafka topic names for all domain events.
/// Supports multi-tenant topic naming with optional prefixes.
/// </summary>
public sealed record KafkaTopics
{
    /// <summary>
    /// Optional prefix for all topics (e.g., "dev.", "prod.").
    /// </summary>
    [MaxLength(50, ErrorMessage = "TopicPrefix cannot exceed 50 characters")]
    public string TopicPrefix { get; init; } = string.Empty;

    // Identity domain topics
    /// <summary>
    /// Topic for user registration events.
    /// </summary>
    [Required(ErrorMessage = "UserRegistered topic is required")]
    [MinLength(1, ErrorMessage = "UserRegistered topic cannot be empty")]
    public string UserRegistered { get; init; } = string.Empty;

    /// <summary>
    /// Topic for email verification code notifications.
    /// </summary>
    [Required(ErrorMessage = "SendVerificationCode topic is required")]
    [MinLength(1, ErrorMessage = "SendVerificationCode topic cannot be empty")]
    public string SendVerificationCode { get; init; } = string.Empty;

    /// <summary>
    /// Topic for user reset password start events.
    /// </summary>
    [Required(ErrorMessage = "UserResetPasswordStarted topic is required")]
    [MinLength(1, ErrorMessage = "UserResetPasswordStarted topic cannot be empty")]
    public string UserResetPasswordStarted { get; init; } = string.Empty;

    // Appointment domain topics
    /// <summary>
    /// Topic for appointment creation events.
    /// </summary>
    [Required(ErrorMessage = "AppointmentCreated topic is required")]
    [MinLength(1, ErrorMessage = "AppointmentCreated topic cannot be empty")]
    public string AppointmentCreated { get; init; } = string.Empty;

    /// <summary>
    /// Topic for appointment cancellation events.
    /// </summary>
    [Required(ErrorMessage = "AppointmentCancelled topic is required")]
    [MinLength(1, ErrorMessage = "AppointmentCancelled topic cannot be empty")]
    public string AppointmentCancelled { get; init; } = string.Empty;

    /// <summary>
    /// Gets the full topic name with prefix applied.
    /// </summary>
    public string GetFullTopicName(string topicName) =>
        string.IsNullOrEmpty(TopicPrefix) ? topicName : $"{TopicPrefix}{topicName}";
}
