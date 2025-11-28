using Div.Common.Models;
using Div.Common.Services.Outbox;

namespace Div.Files.Tests.TestInfrastructure;

internal sealed class FakeOutboxService : IOutboxService
{
    public List<(string Topic, object Payload, string? PartitionKey, string? IdempotencyKey)> Messages { get; } = [];

    public Task<Guid> AddMessageAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
        => AddMessageAsync(topic, message, null, null, null, cancellationToken);

    public Task<Guid> AddMessageAsync<T>(string topic, T message, string? idempotencyKey, int? maxRetryCount = null, CancellationToken cancellationToken = default)
        => AddMessageAsync(topic, message, null, idempotencyKey, maxRetryCount, cancellationToken);

    public Task<Guid> AddMessageAsync<T>(string topic, T message, string? partitionKey, string? idempotencyKey, int? maxRetryCount = null, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        Messages.Add((topic, message!, partitionKey, idempotencyKey));
        return Task.FromResult(id);
    }

    public Task<IEnumerable<OutboxMessage>> GetPendingMessagesAsync(int batchSize = 10, CancellationToken cancellationToken = default)
        => Task.FromResult<IEnumerable<OutboxMessage>>(Array.Empty<OutboxMessage>());

    public Task MarkAsProcessedAsync(Guid messageId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task MarkAsFailedAsync(Guid messageId, string error, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task<int> CleanupProcessedAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
        => Task.FromResult(0);
}
