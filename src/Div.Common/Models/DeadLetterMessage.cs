namespace Div.Common.Models;

/// <summary>
/// Represents a message that failed to process after exhausting all retry attempts.
/// Messages are moved to the Dead Letter Queue (DLQ) for manual inspection and potential retry.
/// </summary>
public sealed class DeadLetterMessage
{
    public Guid Id { get; init; }

    public Guid OriginalMessageId { get; init; }

    public required string Topic { get; init; }

    public required string MessageType { get; init; }

    public required string Payload { get; init; }

    public DateTime OriginalCreatedAt { get; init; }

    public DateTime MovedToDlqAt { get; init; }

    public int TotalRetryCount { get; init; }

    public required string LastError { get; init; }

    public string? ErrorStackTrace { get; init; }

    public bool IsReprocessed { get; set; }

    public DateTime? ReprocessedAt { get; set; }

    public string? AdminNotes { get; set; }
}
