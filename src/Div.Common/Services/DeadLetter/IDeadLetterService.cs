using Div.Common.Models;

namespace Div.Common.Services.DeadLetter;

/// <summary>
/// Service for managing messages that failed to process after exhausting all retry attempts.
/// Provides Dead Letter Queue (DLQ) functionality for failed outbox messages.
/// </summary>
public interface IDeadLetterService
{
    Task<Guid> MoveToDeadLetterQueueAsync(OutboxMessage message, Exception? exception = null, CancellationToken cancellationToken = default);

    Task<List<DeadLetterMessage>> GetDeadLetterMessagesAsync(string? topic = null, CancellationToken cancellationToken = default);

    Task<DeadLetterMessage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid> ReprocessAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAdminNotesAsync(Guid id, string notes, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
