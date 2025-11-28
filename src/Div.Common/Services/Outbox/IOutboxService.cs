using Div.Common.Models;

namespace Div.Common.Services.Outbox;

/// <summary>
/// Service for managing outbox messages in the Transactional Outbox pattern.
/// </summary>
public interface IOutboxService
{
    Task<Guid> AddMessageAsync<T>(string topic, T message, CancellationToken cancellationToken = default);

    Task<Guid> AddMessageAsync<T>(
        string topic,
        T message,
        string? idempotencyKey,
        int? maxRetryCount = null,
        CancellationToken cancellationToken = default);

    Task<Guid> AddMessageAsync<T>(
        string topic,
        T message,
        string? partitionKey,
        string? idempotencyKey,
        int? maxRetryCount = null,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<OutboxMessage>> GetPendingMessagesAsync(int batchSize = 10, CancellationToken cancellationToken = default);

    Task MarkAsProcessedAsync(Guid messageId, CancellationToken cancellationToken = default);

    Task MarkAsFailedAsync(Guid messageId, string error, CancellationToken cancellationToken = default);

    Task<int> CleanupProcessedAsync(TimeSpan maxAge, CancellationToken cancellationToken = default);
}
