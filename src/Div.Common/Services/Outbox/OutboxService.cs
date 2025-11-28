using System.Text.Json;
using Div.Common.Infrastructure;
using Div.Common.Models;
using Div.Common.Services.DeadLetter;
using Div.Common.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Div.Common.Services.Outbox;

public sealed class OutboxService<TContext> : IOutboxService where TContext : DbContext, IOutboxDbContext
{
    private readonly TContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ResilienceSettings _resilienceSettings;
    private readonly OutboxSettings _outboxSettings;
    private readonly IDeadLetterService _deadLetterService;
    private readonly Random _random = Random.Shared;
    private readonly string _lockOwnerId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";

    public OutboxService(
        TContext context,
        IDateTimeProvider dateTimeProvider,
        IOptions<ResilienceSettings> resilienceOptions,
        IOptions<OutboxSettings> outboxOptions,
        IDeadLetterService deadLetterService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _dateTimeProvider = dateTimeProvider ?? throw new ArgumentNullException(nameof(dateTimeProvider));
        _resilienceSettings = resilienceOptions?.Value ?? throw new ArgumentNullException(nameof(resilienceOptions));
        _outboxSettings = outboxOptions?.Value ?? throw new ArgumentNullException(nameof(outboxOptions));
        _deadLetterService = deadLetterService ?? throw new ArgumentNullException(nameof(deadLetterService));
    }

    public Task<Guid> AddMessageAsync<T>(string topic, T message, CancellationToken cancellationToken = default)
        => AddMessageAsync(topic, message, partitionKey: null, idempotencyKey: null, maxRetryCount: null, cancellationToken);

    public Task<Guid> AddMessageAsync<T>(
        string topic,
        T message,
        string? idempotencyKey,
        int? maxRetryCount = null,
        CancellationToken cancellationToken = default)
        => AddMessageAsync(topic, message, partitionKey: null, idempotencyKey, maxRetryCount, cancellationToken);

    public async Task<Guid> AddMessageAsync<T>(
        string topic,
        T message,
        string? partitionKey,
        string? idempotencyKey,
        int? maxRetryCount = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (string.IsNullOrWhiteSpace(topic))
        {
            throw new ArgumentException("Topic cannot be empty.", nameof(topic));
        }

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await _context.OutboxMessages
                .Where(x => x.IdempotencyKey == idempotencyKey)
                .FirstOrDefaultAsync(cancellationToken);

            if (existing != null)
            {
                return existing.Id;
            }
        }

        var outboxMessage = new OutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = topic,
            PartitionKey = partitionKey,
            MessageType = typeof(T).FullName ?? typeof(T).Name,
            Payload = JsonSerializer.Serialize(message),
            CreatedAt = _dateTimeProvider.UtcNow,
            IdempotencyKey = idempotencyKey,
            MaxRetryCount = maxRetryCount,
            IsProcessed = false,
            RetryCount = 0
        };

        _context.OutboxMessages.Add(outboxMessage);
        await _context.SaveChangesAsync(cancellationToken);
        return outboxMessage.Id;
    }

    public async Task<IEnumerable<OutboxMessage>> GetPendingMessagesAsync(
        int batchSize = 10,
        CancellationToken cancellationToken = default)
    {
        var now = _dateTimeProvider.UtcNow;
        var resolvedBatchSize = batchSize <= 0 ? 10 : batchSize;
        var lockExpiresAt = now.AddSeconds(_outboxSettings.MessageLockTimeoutSeconds);
        var isInMemoryProvider = _context.Database.ProviderName?.Contains("InMemory", StringComparison.OrdinalIgnoreCase) == true;

        var candidates = await _context.OutboxMessages
            .Where(m => !m.IsProcessed &&
                        (m.NextRetryAt == null || m.NextRetryAt <= now) &&
                        (m.LockedUntil == null || m.LockedUntil <= now))
            .OrderBy(m => m.NextRetryAt ?? m.CreatedAt)
            .ThenBy(m => m.CreatedAt)
            .Take(resolvedBatchSize)
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return [];
        }

        if (isInMemoryProvider)
        {
            foreach (var message in candidates)
            {
                message.LockedBy = _lockOwnerId;
                message.LockedUntil = lockExpiresAt;
            }

            await _context.SaveChangesAsync(cancellationToken);
            return candidates;
        }

        var lockedMessages = new List<OutboxMessage>(candidates.Count);

        foreach (var message in candidates)
        {
            var updated = await _context.OutboxMessages
                .Where(m => m.Id == message.Id &&
                            !m.IsProcessed &&
                            (m.LockedUntil == null || m.LockedUntil <= now))
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.LockedBy, _lockOwnerId)
                    .SetProperty(m => m.LockedUntil, lockExpiresAt), cancellationToken);

            if (updated == 1)
            {
                message.LockedBy = _lockOwnerId;
                message.LockedUntil = lockExpiresAt;
                lockedMessages.Add(message);
            }
        }

        return lockedMessages;
    }

    public async Task MarkAsProcessedAsync(Guid messageId, CancellationToken cancellationToken = default)
    {
        var message = await _context.OutboxMessages.FindAsync([messageId], cancellationToken);
        if (message == null)
        {
            return;
        }

        message.IsProcessed = true;
        message.ProcessedAt = _dateTimeProvider.UtcNow;
        message.LockedBy = null;
        message.LockedUntil = null;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAsFailedAsync(Guid messageId, string error, CancellationToken cancellationToken = default)
    {
        var message = await _context.OutboxMessages.FindAsync([messageId], cancellationToken);
        if (message == null)
        {
            return;
        }

        message.LastError = error;
        message.RetryCount += 1;

        var maxRetries = message.MaxRetryCount ?? _resilienceSettings.MaxRetries;
        if (message.RetryCount >= maxRetries)
        {
            await _deadLetterService.MoveToDeadLetterQueueAsync(message, new InvalidOperationException(error), cancellationToken);
            _context.OutboxMessages.Remove(message);
            await _context.SaveChangesAsync(cancellationToken);
            return;
        }

        message.NextRetryAt = _dateTimeProvider.UtcNow.AddMilliseconds(CalculateRetryDelayMs(message.RetryCount));
        message.LockedBy = null;
        message.LockedUntil = null;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CleanupProcessedAsync(TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        if (maxAge <= TimeSpan.Zero)
        {
            return 0;
        }

        var cutoff = _dateTimeProvider.UtcNow.Add(-maxAge);

        var staleMessages = await _context.OutboxMessages
            .Where(m => m.IsProcessed && m.ProcessedAt != null && m.ProcessedAt <= cutoff)
            .ToListAsync(cancellationToken);

        if (staleMessages.Count == 0)
        {
            return 0;
        }

        _context.OutboxMessages.RemoveRange(staleMessages);
        await _context.SaveChangesAsync(cancellationToken);
        return staleMessages.Count;
    }

    private int CalculateRetryDelayMs(int retryCount)
    {
        var baseDelay = _resilienceSettings.BaseRetryDelayMs;
        var exponential = baseDelay * Math.Pow(2, retryCount - 1);
        var capped = Math.Min(exponential, 300000); // Cap at 5 minutes to avoid runaway delays

        var jitter = _random.Next(0, baseDelay);
        return (int)Math.Max(baseDelay, capped + jitter);
    }
}
