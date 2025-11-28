using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Div.Common.Diagnostics;

/// <summary>
/// Central diagnostics infrastructure for Common library.
/// Provides ActivitySource for distributed tracing and Meter for metrics.
/// </summary>
public static class CommonDiagnostics
{
    /// <summary>
    /// Activity source name for distributed tracing.
    /// </summary>
    private const string ActivitySourceName = "Div.Common";

    /// <summary>
    /// Meter name for metrics collection.
    /// </summary>
    private const string MeterName = "Div.Common";

    /// <summary>
    /// ActivitySource for distributed tracing (OpenTelemetry).
    /// Use this for creating spans in business logic.
    /// </summary>
    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, "1.0.0");

    /// <summary>
    /// Meter for metrics collection (OpenTelemetry).
    /// Use this for creating counters, histograms, and gauges.
    /// </summary>
    private static readonly Meter Meter = new(MeterName, "1.0.0");

    // ============================================================================
    // OUTBOX METRICS
    // ============================================================================

    /// <summary>
    /// Counter: Total number of messages added to outbox.
    /// </summary>
    public static readonly Counter<long> OutboxMessagesAdded = Meter.CreateCounter<long>(
        name: "div.common.outbox.messages.added",
        unit: "messages",
        description: "Total number of messages added to the outbox");

    /// <summary>
    /// Counter: Total number of messages successfully published from outbox.
    /// </summary>
    public static readonly Counter<long> OutboxMessagesPublished = Meter.CreateCounter<long>(
        name: "div.common.outbox.messages.published",
        unit: "messages",
        description: "Total number of messages successfully published from outbox");

    /// <summary>
    /// Counter: Total number of messages failed to publish.
    /// </summary>
    public static readonly Counter<long> OutboxMessagesPublishFailed = Meter.CreateCounter<long>(
        name: "div.common.outbox.messages.publish_failed",
        unit: "messages",
        description: "Total number of messages that failed to publish");

    /// <summary>
    /// Counter: Total number of messages moved to Dead Letter Queue.
    /// </summary>
    public static readonly Counter<long> OutboxMessagesMovedToDlq = Meter.CreateCounter<long>(
        name: "div.common.outbox.messages.moved_to_dlq",
        unit: "messages",
        description: "Total number of messages moved to Dead Letter Queue");

    /// <summary>
    /// Histogram: Outbox message processing duration.
    /// </summary>
    public static readonly Histogram<double> OutboxProcessingDuration = Meter.CreateHistogram<double>(
        name: "div.common.outbox.processing.duration",
        unit: "ms",
        description: "Duration of outbox message processing");

    /// <summary>
    /// Gauge: Current number of pending messages in outbox (observable).
    /// </summary>
    private static long _outboxPendingCount = 0;
    public static readonly ObservableGauge<long> OutboxPendingMessages = Meter.CreateObservableGauge<long>(
        name: "div.common.outbox.messages.pending",
        observeValue: () => _outboxPendingCount,
        unit: "messages",
        description: "Current number of pending messages in outbox");

    /// <summary>
    /// Update the observable gauge for pending outbox messages.
    /// </summary>
    public static void SetOutboxPendingCount(long count) => _outboxPendingCount = count;

    // ============================================================================
    // KAFKA METRICS
    // ============================================================================

    /// <summary>
    /// Counter: Total number of events published to Kafka.
    /// </summary>
    public static readonly Counter<long> KafkaEventsPublished = Meter.CreateCounter<long>(
        name: "div.common.kafka.events.published",
        unit: "events",
        description: "Total number of events successfully published to Kafka");

    /// <summary>
    /// Counter: Total number of Kafka publish failures.
    /// </summary>
    public static readonly Counter<long> KafkaPublishFailed = Meter.CreateCounter<long>(
        name: "div.common.kafka.events.publish_failed",
        unit: "events",
        description: "Total number of Kafka publish failures");

    /// <summary>
    /// Histogram: Kafka publish duration.
    /// </summary>
    public static readonly Histogram<double> KafkaPublishDuration = Meter.CreateHistogram<double>(
        name: "div.common.kafka.publish.duration",
        unit: "ms",
        description: "Duration of Kafka publish operation");

    /// <summary>
    /// Counter: Circuit breaker state changes.
    /// Tags: state (open, closed, half_open)
    /// </summary>
    public static readonly Counter<long> KafkaCircuitBreakerStateChanges = Meter.CreateCounter<long>(
        name: "div.common.kafka.circuit_breaker.state_changes",
        unit: "changes",
        description: "Circuit breaker state changes");

    // ============================================================================
    // DEAD LETTER QUEUE METRICS
    // ============================================================================

    /// <summary>
    /// Counter: Total messages moved to DLQ.
    /// </summary>
    public static readonly Counter<long> DlqMessagesAdded = Meter.CreateCounter<long>(
        name: "div.common.dlq.messages.added",
        unit: "messages",
        description: "Total number of messages added to Dead Letter Queue");

    /// <summary>
    /// Counter: Total messages reprocessed from DLQ.
    /// </summary>
    public static readonly Counter<long> DlqMessagesReprocessed = Meter.CreateCounter<long>(
        name: "div.common.dlq.messages.reprocessed",
        unit: "messages",
        description: "Total number of messages reprocessed from DLQ");

    /// <summary>
    /// Gauge: Current number of messages in DLQ (observable).
    /// </summary>
    private static long _dlqMessageCount = 0;
    public static readonly ObservableGauge<long> DlqPendingMessages = Meter.CreateObservableGauge<long>(
        name: "div.common.dlq.messages.pending",
        observeValue: () => _dlqMessageCount,
        unit: "messages",
        description: "Current number of messages in Dead Letter Queue");

    /// <summary>
    /// Update the observable gauge for DLQ message count.
    /// </summary>
    public static void SetDlqMessageCount(long count) => _dlqMessageCount = count;

    // ============================================================================
    // ACTIVITY TAGS (for distributed tracing)
    // ============================================================================

    public const string TagMessageId = "message.id";
    public const string TagTopic = "messaging.topic";
    public const string TagEventType = "event.type";
    public const string TagRetryCount = "retry.count";
    public const string TagErrorCode = "error.code";
    public const string TagCircuitBreakerState = "circuit_breaker.state";
}
